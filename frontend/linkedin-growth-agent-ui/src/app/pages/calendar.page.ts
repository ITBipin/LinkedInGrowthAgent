import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { PostSummary, PublishingJob } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-calendar-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Publishing Calendar & Queue</h1>
        <p class="page-subtitle">Schedule approved posts or publish manually when LinkedIn API approval is unavailable.</p>
      </div>
    </div>

    <div class="saas-card" style="margin-bottom:20px;">
      <div class="saas-card-header"><h2 class="saas-card-title">Approved Posts Ready to Publish ({{ approvedPosts().length }})</h2></div>
      @for (p of approvedPosts(); track p.id) {
        <div class="approved-row">
          <div style="flex:1;">
            <div style="font-weight:600;">{{ p.latestTitle }}</div>
            <div style="font-size:0.76rem;color:var(--text-muted)">v{{ p.currentVersionNumber }} • Status: {{ p.status }}</div>
          </div>
          <div style="display:flex;gap:8px;align-items:center;flex-wrap:wrap;">
            <input type="datetime-local" class="form-control" style="width:210px;" [(ngModel)]="scheduleDates[p.id]" />
            <button class="btn-secondary" (click)="schedule(p.id)">Schedule</button>
            <button class="btn-primary" (click)="publishApi(p.id)">Publish via API</button>
            <button class="btn-success" (click)="openManualPublish(p.id)">Manual Publish</button>
          </div>
        </div>
        @if (manualPostId() === p.id) {
          <div class="manual-box">
            <div style="font-weight:600;margin-bottom:8px;">Manual LinkedIn Publishing Fallback</div>
            <div style="display:flex;gap:8px;flex-wrap:wrap;margin-bottom:10px;">
              <button class="btn-secondary" (click)="copyFormattedPost(p.id)">1. Copy Post Text</button>
              <a href="https://www.linkedin.com/feed/" target="_blank" rel="noopener" class="btn-secondary">2. Open LinkedIn ↗</a>
            </div>
            <div style="display:flex;gap:8px;align-items:center;">
              <input class="form-control" [(ngModel)]="manualUrl" placeholder="3. Paste published LinkedIn post URL (https://www.linkedin.com/posts/...)" />
              <button class="btn-primary" (click)="confirmManual(p.id)">Confirm Published</button>
            </div>
          </div>
        }
      } @empty {
        <div class="empty-state">No approved posts awaiting scheduling. Approve a post in Pending Approvals first.</div>
      }
    </div>

    <div class="saas-card">
      <div class="saas-card-header"><h2 class="saas-card-title">Publishing Jobs Queue & Reconciliation</h2></div>
      @if (queue().length === 0) {
        <div class="empty-state">No publishing jobs queued yet.</div>
      } @else {
        <table class="data-table">
          <thead>
            <tr>
              <th>Post</th>
              <th>Mode</th>
              <th>Scheduled (UTC)</th>
              <th>Status</th>
              <th>Attempts</th>
              <th>Action</th>
            </tr>
          </thead>
          <tbody>
            @for (j of queue(); track j.id) {
              <tr>
                <td>
                  <div style="font-weight:600;">{{ j.postTitle }}</div>
                  <div class="mono" style="font-size:0.72rem;color:var(--text-muted)">{{ j.idempotencyKey }}</div>
                </td>
                <td>{{ j.publishMode }}</td>
                <td>{{ j.scheduledForUtc | date:'medium' }}</td>
                <td>
                  <span class="badge"
                    [class.badge-success]="j.status === 'Succeeded'"
                    [class.badge-warning]="j.status === 'Queued' || j.status === 'OutcomeUnknown'"
                    [class.badge-danger]="j.status === 'Failed'">{{ j.status }}</span>
                  @if (j.lastError) {
                    <div style="font-size:0.74rem;color:var(--accent-danger);max-width:260px;">{{ j.lastError }}</div>
                  }
                </td>
                <td>{{ j.attemptCount }}</td>
                <td>
                  @if (j.status === 'Queued') {
                    <button class="btn-danger" (click)="cancel(j.id)">Cancel</button>
                  } @else if (j.status === 'OutcomeUnknown') {
                    <div style="display:flex;gap:6px;">
                      <button class="btn-success" (click)="reconcile(j.id, true)">Mark Published</button>
                      <button class="btn-danger" (click)="reconcile(j.id, false)">Mark Failed</button>
                    </div>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      }
    </div>
  `,
  styles: [`
    .approved-row { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 12px; padding: 12px 0; border-bottom: 1px solid var(--border-subtle); }
    .manual-box { background: var(--bg-canvas); border: 1px solid var(--accent-success); border-radius: 10px; padding: 14px; margin: 10px 0 14px; }
  `]
})
export class CalendarPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly approvedPosts = signal<PostSummary[]>([]);
  readonly queue = signal<PublishingJob[]>([]);
  readonly manualPostId = signal<string | null>(null);
  scheduleDates: Record<string, string> = {};
  manualUrl = '';

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.api.getPosts(1, 30, 'Approved').subscribe(r => this.approvedPosts.set(r.items));
    this.api.getPublishingQueue().subscribe(q => this.queue.set(q));
  }

  schedule(postId: string): void {
    const dt = this.scheduleDates[postId];
    if (!dt) {
      this.toast.error('Select a future date and time first.');
      return;
    }
    this.api.schedulePost(postId, new Date(dt).toISOString()).subscribe(() => {
      this.toast.success('Post scheduled in Hangfire queue.');
      this.load();
    });
  }

  publishApi(postId: string): void {
    this.api.publishNow(postId, 'LinkedInApi').subscribe(job => {
      this.toast.info(`Job status: ${job.status}`);
      this.load();
    });
  }

  openManualPublish(postId: string): void {
    this.manualPostId.set(this.manualPostId() === postId ? null : postId);
  }

  copyFormattedPost(postId: string): void {
    this.api.getPost(postId).subscribe(detail => {
      const text = detail.currentVersion?.formattedLinkedInPreview ?? '';
      navigator.clipboard?.writeText(text);
      this.toast.success('Post copied to clipboard!');
    });
  }

  confirmManual(postId: string): void {
    if (!this.manualUrl.trim()) {
      this.toast.error('Enter the published LinkedIn post URL.');
      return;
    }
    this.api.recordManualPublish(postId, this.manualUrl.trim()).subscribe(() => {
      this.toast.success('Manual publish recorded in history!');
      this.manualUrl = '';
      this.manualPostId.set(null);
      this.load();
    });
  }

  cancel(jobId: string): void {
    this.api.cancelJob(jobId).subscribe(() => {
      this.toast.info('Scheduled job cancelled.');
      this.load();
    });
  }

  reconcile(jobId: string, succeeded: boolean): void {
    const url = succeeded ? prompt('Enter published LinkedIn URL (optional):') ?? '' : '';
    this.api.reconcileJob(jobId, succeeded, url).subscribe(() => {
      this.toast.success('Outcome reconciled.');
      this.load();
    });
  }
}
