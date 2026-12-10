import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { ApiService } from '../core/api.service';
import { PendingApprovalItem } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-approvals-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Pending Human Approvals</h1>
        <p class="page-subtitle">Approvals bind to an exact version & SHA-256 content hash. Any later edit automatically invalidates approval.</p>
      </div>
    </div>

    @if (items().length === 0) {
      <div class="saas-card empty-state">No posts waiting for approval right now.</div>
    } @else {
      @for (item of items(); track item.postVersionId) {
        <div class="saas-card" style="margin-bottom:16px;">
          <div class="saas-card-header">
            <div>
              <h3 style="margin:0;">{{ item.title }}</h3>
              <div style="font-size:0.76rem;color:var(--text-muted);margin-top:4px;">
                v{{ item.versionNumber }} • Hash: <span class="mono">{{ item.contentHash.slice(0, 16) }}</span>
                • AI Score: {{ item.latestReviewScore ?? 'Not scored' }}/100
              </div>
            </div>
            <div style="display:flex;gap:8px;align-items:center;">
              <span class="badge badge-warning">{{ item.status }}</span>
              <a [routerLink]="['/studio', item.postId]" class="btn-secondary">Edit in Studio</a>
            </div>
          </div>

          <div class="approval-body">
            <p><strong>Hook:</strong> {{ item.openingHook }}</p>
            <p style="white-space:pre-line;">{{ item.mainContent }}</p>
            @if (item.practicalExample) {
              <pre class="mono code-box">{{ item.practicalExample }}</pre>
            }
            <p><strong>CTA:</strong> {{ item.callToAction }}</p>
          </div>

          <div style="display:flex;gap:10px;align-items:center;margin-top:14px;flex-wrap:wrap;">
            <input class="form-control" style="flex:1;min-width:220px;" [(ngModel)]="notes[item.postId]" placeholder="Approval note or rejection reason..." />
            <button class="btn-success" (click)="approve(item)">
              <span class="material-icons-round">check</span> Approve Version v{{ item.versionNumber }}
            </button>
            <button class="btn-secondary" (click)="reject(item, true)">Request Changes</button>
            <button class="btn-danger" (click)="reject(item, false)">Reject</button>
          </div>
        </div>
      }
    }
  `,
  styles: [`
    .approval-body { font-size: 0.88rem; line-height: 1.55; background: var(--bg-canvas); padding: 14px; border-radius: 8px; border: 1px solid var(--border-subtle); }
    .code-box { background: var(--bg-surface-elevated); padding: 10px; border-radius: 6px; overflow-x: auto; font-size: 0.8rem; }
  `]
})
export class ApprovalsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly items = signal<PendingApprovalItem[]>([]);
  notes: Record<string, string> = {};

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.api.getPendingApprovals().subscribe(list => this.items.set(list));
  }

  approve(item: PendingApprovalItem): void {
    this.api.approvePost(item.postId, item.postVersionId, this.notes[item.postId]).subscribe(() => {
      this.toast.success('Post approved and hash-locked for publishing.');
      this.load();
    });
  }

  reject(item: PendingApprovalItem, requestMod: boolean): void {
    const reason = this.notes[item.postId]?.trim() || 'Needs revision before publishing';
    this.api.rejectPost(item.postId, reason, requestMod).subscribe(() => {
      this.toast.info(requestMod ? 'Modification requested.' : 'Post rejected.');
      this.load();
    });
  }
}
