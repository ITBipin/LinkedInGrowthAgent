import { Component, ElementRef, OnInit, ViewChild, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import Chart from 'chart.js/auto';
import { ApiService } from '../core/api.service';
import { AnalyticsOverview, FollowerTrendPoint } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-analytics-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Analytics & Performance Snapshots</h1>
        <p class="page-subtitle">Real metrics from authorized LinkedIn sync or manual CSV/snapshot imports. Zero fabricated metrics.</p>
      </div>
    </div>

    @if (overview(); as ov) {
      <div class="grid-cards">
        <div class="saas-card"><div class="kpi-l">Followers</div><div class="kpi-v">{{ ov.totalFollowers | number }}</div></div>
        <div class="saas-card"><div class="kpi-l">Profile Views (30d)</div><div class="kpi-v">{{ ov.profileViewsLast30Days | number }}</div></div>
        <div class="saas-card"><div class="kpi-l">Search Appearances (30d)</div><div class="kpi-v">{{ ov.searchAppearancesLast30Days | number }}</div></div>
        <div class="saas-card"><div class="kpi-l">Total Impressions</div><div class="kpi-v">{{ ov.totalImpressions | number }}</div></div>
        <div class="saas-card"><div class="kpi-l">Avg Engagement</div><div class="kpi-v">{{ ov.averageEngagementRate }}%</div></div>
      </div>
    }

    <div class="grid-2" style="margin-bottom:20px;">
      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">Follower & Profile View Trend</h2></div>
        <canvas #followerCanvas height="180"></canvas>
      </div>
      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">Category Performance</h2></div>
        <canvas #categoryCanvas height="180"></canvas>
      </div>
    </div>

    <div class="grid-2">
      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">Manual Metric Snapshot Entry</h2></div>
        <div class="grid-2" style="gap:10px;">
          <div class="form-field"><label>Date</label><input type="date" class="form-control" [(ngModel)]="snapDate" /></div>
          <div class="form-field"><label>Total Followers</label><input type="number" class="form-control" [(ngModel)]="snapFollowers" /></div>
          <div class="form-field"><label>New Followers</label><input type="number" class="form-control" [(ngModel)]="snapNewFollowers" /></div>
          <div class="form-field"><label>Profile Views</label><input type="number" class="form-control" [(ngModel)]="snapProfileViews" /></div>
          <div class="form-field"><label>Search Appearances</label><input type="number" class="form-control" [(ngModel)]="snapSearch" /></div>
          <div class="form-field"><label>Recruiter Views (Optional)</label><input type="number" class="form-control" [(ngModel)]="snapRecruiterViews" /></div>
        </div>
        <button class="btn-primary" (click)="saveSnapshot()">Save Snapshot</button>
      </div>

      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">CSV Metrics Import</h2></div>
        <p style="font-size:0.8rem;color:var(--text-secondary);margin-top:0;">
          Columns: <code>Date,TotalFollowers,NewFollowers,ProfileViews,SearchAppearances,RecruiterViews</code>
        </p>
        <textarea class="form-control mono" style="min-height:110px;" [(ngModel)]="csvText"></textarea>
        <button class="btn-secondary" style="margin-top:10px;" (click)="importCsv()">Import CSV Rows</button>
      </div>
    </div>
  `,
  styles: [`
    .kpi-l { font-size: 0.76rem; color: var(--text-secondary); font-weight: 600; text-transform: uppercase; }
    .kpi-v { font-size: 1.75rem; font-weight: 700; margin-top: 6px; }
  `]
})
export class AnalyticsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  @ViewChild('followerCanvas') followerCanvas?: ElementRef<HTMLCanvasElement>;
  @ViewChild('categoryCanvas') categoryCanvas?: ElementRef<HTMLCanvasElement>;

  readonly overview = signal<AnalyticsOverview | null>(null);
  private followerChart?: Chart;
  private categoryChart?: Chart;

  snapDate = new Date().toISOString().slice(0, 10);
  snapFollowers = 0;
  snapNewFollowers = 0;
  snapProfileViews = 0;
  snapSearch = 0;
  snapRecruiterViews: number | null = null;

  csvText = 'Date,TotalFollowers,NewFollowers,ProfileViews,SearchAppearances,RecruiterViews\n2026-12-01,1240,18,95,42,6\n2026-12-08,1275,35,128,58,9';

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.api.getAnalyticsOverview().subscribe(ov => {
      this.overview.set(ov);
      setTimeout(() => this.renderCategoryChart(ov), 50);
    });
    this.api.getFollowerGrowth(90).subscribe(pts => {
      setTimeout(() => this.renderFollowerChart(pts), 50);
    });
  }

  saveSnapshot(): void {
    this.api.recordProfileSnapshot({
      snapshotDateUtc: new Date(this.snapDate).toISOString(),
      totalFollowers: Number(this.snapFollowers),
      newFollowers: Number(this.snapNewFollowers),
      profileViews: Number(this.snapProfileViews),
      searchAppearances: Number(this.snapSearch),
      recruiterProfileViews: this.snapRecruiterViews
    }).subscribe(() => {
      this.toast.success('Profile metric snapshot recorded.');
      this.load();
    });
  }

  importCsv(): void {
    this.api.importAnalyticsCsv(this.csvText).subscribe(count => {
      this.toast.success(`Imported ${count} historical metric rows.`);
      this.load();
    });
  }

  private renderFollowerChart(pts: FollowerTrendPoint[]): void {
    if (!this.followerCanvas) return;
    this.followerChart?.destroy();
    this.followerChart = new Chart(this.followerCanvas.nativeElement, {
      type: 'line',
      data: {
        labels: pts.map(p => p.snapshotDateUtc.slice(0, 10)),
        datasets: [
          { label: 'Total Followers', data: pts.map(p => p.totalFollowers), borderColor: '#0ea5e9', tension: 0.3 },
          { label: 'Profile Views', data: pts.map(p => p.profileViews), borderColor: '#10b981', tension: 0.3 }
        ]
      }
    });
  }

  private renderCategoryChart(ov: AnalyticsOverview): void {
    if (!this.categoryCanvas) return;
    this.categoryChart?.destroy();
    this.categoryChart = new Chart(this.categoryCanvas.nativeElement, {
      type: 'bar',
      data: {
        labels: ov.categoryPerformance.map(c => c.categoryName),
        datasets: [
          { label: 'Total Impressions', data: ov.categoryPerformance.map(c => c.totalImpressions), backgroundColor: '#0a66c2' }
        ]
      }
    });
  }
}
