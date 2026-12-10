import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { ApiService } from '../core/api.service';
import { AnalyticsOverview, PostSummary } from '../core/models';

@Component({
  selector: 'app-dashboard-page',
  standalone: true,
  imports: [CommonModule, RouterModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Growth Command Center</h1>
        <p class="page-subtitle">Real-time pipeline overview. All posts require your explicit approval before publishing.</p>
      </div>
      <div style="display:flex; gap:10px;">
        <a routerLink="/research" class="btn-secondary">
          <span class="material-icons-round">travel_explore</span> Discover Topics
        </a>
        <a routerLink="/studio" class="btn-primary">
          <span class="material-icons-round">auto_awesome</span> Generate New Post
        </a>
      </div>
    </div>

    @if (loading()) {
      <div class="saas-card">Loading live workspace metrics...</div>
    } @else if (overview(); as ov) {
      <div class="grid-cards">
        <div class="saas-card kpi-card">
          <span class="kpi-label">Pending Approvals</span>
          <div class="kpi-value">{{ ov.pendingApprovalsCount }}</div>
          <a routerLink="/approvals" class="kpi-link">Review queue →</a>
        </div>
        <div class="saas-card kpi-card">
          <span class="kpi-label">Active Drafts</span>
          <div class="kpi-value">{{ ov.draftsCount }}</div>
          <a routerLink="/studio" class="kpi-link">Open Content Studio →</a>
        </div>
        <div class="saas-card kpi-card">
          <span class="kpi-label">Scheduled Posts</span>
          <div class="kpi-value">{{ ov.scheduledCount }}</div>
          <a routerLink="/calendar" class="kpi-link">View Calendar →</a>
        </div>
        <div class="saas-card kpi-card">
          <span class="kpi-label">Published Posts</span>
          <div class="kpi-value">{{ ov.totalPublishedPosts }}</div>
          <a routerLink="/history" class="kpi-link">Publishing History →</a>
        </div>
        <div class="saas-card kpi-card">
          <span class="kpi-label">Total Followers</span>
          <div class="kpi-value">{{ ov.hasRealMetrics ? (ov.totalFollowers | number) : '—' }}</div>
          <span class="kpi-sub">{{ ov.hasRealMetrics ? ('+' + ov.newFollowersLast30Days + ' in 30d') : 'Import CSV or sync LinkedIn' }}</span>
        </div>
        <div class="saas-card kpi-card">
          <span class="kpi-label">Avg Engagement Rate</span>
          <div class="kpi-value">{{ ov.hasRealMetrics ? (ov.averageEngagementRate + '%') : '—' }}</div>
          <a routerLink="/analytics" class="kpi-link">Analytics & CSV Import →</a>
        </div>
      </div>

      <div class="grid-2">
        <div class="saas-card">
          <div class="saas-card-header">
            <h2 class="saas-card-title">Recent Content Pipeline</h2>
            <a routerLink="/studio" class="kpi-link">All posts</a>
          </div>
          @if (recentPosts().length === 0) {
            <div class="empty-state">
              No posts generated yet. Start in <a routerLink="/studio">AI Content Studio</a> or <a routerLink="/research">Research Topics</a>.
            </div>
          } @else {
            <table class="data-table">
              <thead>
                <tr>
                  <th>Title</th>
                  <th>Status</th>
                  <th>AI Score</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                @for (p of recentPosts(); track p.id) {
                  <tr>
                    <td>
                      <div style="font-weight:600">{{ p.latestTitle }}</div>
                      <div style="font-size:0.75rem;color:var(--text-muted)">{{ p.contentPillarName || p.contentType }} • v{{ p.currentVersionNumber }}</div>
                    </td>
                    <td><span class="badge" [class.badge-success]="p.status === 'Approved' || p.status === 'Published'" [class.badge-warning]="p.status === 'PendingApproval'">{{ p.status }}</span></td>
                    <td>{{ p.latestReviewScore ? (p.latestReviewScore + '/100') : 'Not reviewed' }}</td>
                    <td><a [routerLink]="['/studio', p.id]" class="btn-secondary">Open</a></td>
                  </tr>
                }
              </tbody>
            </table>
          }
        </div>

        <div class="saas-card">
          <div class="saas-card-header">
            <h2 class="saas-card-title">Human-in-the-Loop Safeguards</h2>
          </div>
          <ul class="guard-list">
            <li><span class="material-icons-round text-ok">check_circle</span> Every post requires explicit human approval tied to a SHA-256 content hash.</li>
            <li><span class="material-icons-round text-ok">check_circle</span> Editing an approved post automatically invalidates approval and requires re-approval.</li>
            <li><span class="material-icons-round text-ok">check_circle</span> Automated likes, comments, DMs, connection requests, and scraping are strictly disabled.</li>
            <li><span class="material-icons-round text-ok">check_circle</span> Manual publishing fallback works fully even without LinkedIn API approval.</li>
          </ul>
        </div>
      </div>
    }
  `,
  styles: [`
    .kpi-card { display: flex; flex-direction: column; gap: 6px; }
    .kpi-label { font-size: 0.78rem; color: var(--text-secondary); font-weight: 600; text-transform: uppercase; letter-spacing: 0.04em; }
    .kpi-value { font-size: 1.9rem; font-weight: 700; }
    .kpi-link { font-size: 0.8rem; color: var(--accent-primary); text-decoration: none; font-weight: 600; }
    .kpi-sub { font-size: 0.78rem; color: var(--text-muted); }
    .guard-list { list-style: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: 12px; }
    .guard-list li { display: flex; align-items: flex-start; gap: 10px; font-size: 0.875rem; color: var(--text-secondary); line-height: 1.45; }
    .text-ok { color: var(--accent-success); font-size: 18px; margin-top: 2px; }
  `]
})
export class DashboardPage implements OnInit {
  private readonly api = inject(ApiService);
  readonly loading = signal(true);
  readonly overview = signal<AnalyticsOverview | null>(null);
  readonly recentPosts = signal<PostSummary[]>([]);

  ngOnInit(): void {
    this.api.getAnalyticsOverview().subscribe({
      next: ov => {
        this.overview.set(ov);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
    this.api.getPosts(1, 6).subscribe({
      next: res => this.recentPosts.set(res.items),
      error: () => {}
    });
  }
}
