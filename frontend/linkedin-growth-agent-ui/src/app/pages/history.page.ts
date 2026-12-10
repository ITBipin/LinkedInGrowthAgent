import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ApiService } from '../core/api.service';
import { PublishedPost } from '../core/models';

@Component({
  selector: 'app-history-page',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Publishing History</h1>
        <p class="page-subtitle">Immutable audit trail of every published post (API and manual fallback).</p>
      </div>
    </div>

    <div class="saas-card">
      @if (history().length === 0) {
        <div class="empty-state">No published posts yet.</div>
      } @else {
        <table class="data-table">
          <thead>
            <tr>
              <th>Title</th>
              <th>Mode</th>
              <th>Published (UTC)</th>
              <th>LinkedIn Link</th>
            </tr>
          </thead>
          <tbody>
            @for (h of history(); track h.id) {
              <tr>
                <td style="font-weight:600;">{{ h.postTitle }}</td>
                <td><span class="badge badge-info">{{ h.publishMode }}</span></td>
                <td>{{ h.publishedAtUtc | date:'medium' }}</td>
                <td>
                  @if (h.externalPostUrl) {
                    <a [href]="h.externalPostUrl" target="_blank" rel="noopener" style="color:var(--accent-primary)">View on LinkedIn ↗</a>
                  } @else {
                    <span class="mono">{{ h.externalLinkedInPostId || 'Recorded' }}</span>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      }
    </div>
  `
})
export class HistoryPage implements OnInit {
  private readonly api = inject(ApiService);
  readonly history = signal<PublishedPost[]>([]);

  ngOnInit(): void {
    this.api.getPublishingHistory().subscribe(list => this.history.set(list));
  }
}
