import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ApiService } from '../core/api.service';
import { GrowthRecommendations } from '../core/models';

@Component({
  selector: 'app-recommendations-page',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">AI Growth Recommendation Engine</h1>
        <p class="page-subtitle">Editorial recommendations grounded in your historical content mix and engagement data.</p>
      </div>
      <button class="btn-primary" (click)="refresh()" [disabled]="loading()">
        <span class="material-icons-round">auto_awesome</span> {{ loading() ? 'Analyzing...' : 'Refresh Analysis' }}
      </button>
    </div>

    @if (rec(); as r) {
      <div class="saas-card" style="margin-bottom:20px;">
        <h2 class="saas-card-title">Strategic Summary</h2>
        <p style="line-height:1.6;">{{ r.strategicSummary }}</p>
        <div class="badge badge-info">{{ r.disclaimerNote }}</div>
      </div>

      <div class="grid-2">
        <div class="saas-card">
          <h3 class="saas-card-title">Top Performing Topics</h3>
          <ul>@for (x of r.topPerformingTopics; track x) { <li>{{ x }}</li> }</ul>
          <h3 class="saas-card-title" style="margin-top:16px;">Best Formats</h3>
          <ul>@for (x of r.bestFormats; track x) { <li>{{ x }}</li> }</ul>
        </div>
        <div class="saas-card">
          <h3 class="saas-card-title">Underrepresented Pillars</h3>
          <ul>@for (x of r.underrepresentedPillars; track x) { <li>{{ x }}</li> }</ul>
          <h3 class="saas-card-title" style="margin-top:16px;">Recommended Next Posts</h3>
          <ul>@for (x of r.nextContentSuggestions; track x) { <li>{{ x }}</li> }</ul>
        </div>
      </div>
    }
  `
})
export class RecommendationsPage implements OnInit {
  private readonly api = inject(ApiService);
  readonly rec = signal<GrowthRecommendations | null>(null);
  readonly loading = signal(false);

  ngOnInit(): void {
    this.refresh();
  }

  refresh(): void {
    this.loading.set(true);
    this.api.getRecommendations().subscribe({
      next: r => {
        this.rec.set(r);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }
}
