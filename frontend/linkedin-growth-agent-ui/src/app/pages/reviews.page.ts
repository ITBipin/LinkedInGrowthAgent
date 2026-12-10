import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { ApiService } from '../core/api.service';
import { AIReview, PostSummary } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-reviews-page',
  standalone: true,
  imports: [CommonModule, RouterModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">AI Content Quality Review</h1>
        <p class="page-subtitle">100-point rubric evaluation. Note: AI scores never guarantee factual correctness; verify technical claims manually.</p>
      </div>
    </div>

    <div class="grid-2">
      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">Select Post to Inspect / Re-score</h2></div>
        @for (p of posts(); track p.id) {
          <div style="display:flex;justify-content:space-between;align-items:center;padding:10px 0;border-bottom:1px solid var(--border-subtle);">
            <div>
              <div style="font-weight:600;">{{ p.latestTitle }}</div>
              <div style="font-size:0.76rem;color:var(--text-muted)">{{ p.status }} • Score: {{ p.latestReviewScore ?? '—' }}/100</div>
            </div>
            <div style="display:flex;gap:8px;">
              <button class="btn-secondary" (click)="inspect(p.id)">Inspect</button>
              <button class="btn-primary" (click)="runReview(p.id)">Run Review</button>
            </div>
          </div>
        } @empty {
          <div class="empty-state">No posts available yet.</div>
        }
      </div>

      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">Review Breakdown</h2></div>
        @if (latestReview(); as r) {
          <div style="display:flex;align-items:center;gap:12px;margin-bottom:14px;">
            <div style="font-size:2rem;font-weight:800;">{{ r.overallScore }}/100</div>
            <span class="badge" [class.badge-success]="r.passedThreshold" [class.badge-warning]="!r.passedThreshold">
              {{ r.passedThreshold ? 'Passed Threshold' : 'Below Threshold' }} ({{ r.thresholdUsed }})
            </span>
            @if (r.requiresHumanVerification) {
              <span class="badge badge-warning">Human Verification Flagged</span>
            }
          </div>
          <div class="rubric-grid">
            <div>Technical Accuracy: <strong>{{ r.technicalAccuracyScore }}/30</strong></div>
            <div>Audience Relevance: <strong>{{ r.audienceRelevanceScore }}/20</strong></div>
            <div>Readability: <strong>{{ r.readabilityScore }}/15</strong></div>
            <div>Originality: <strong>{{ r.originalityScore }}/15</strong></div>
            <div>Professional Tone: <strong>{{ r.professionalToneScore }}/10</strong></div>
            <div>Career Alignment: <strong>{{ r.careerAlignmentScore }}/10</strong></div>
          </div>
          <div style="margin-top:14px;">
            <strong>Suggestions:</strong>
            <ul>@for (s of r.improvementSuggestions; track s) { <li>{{ s }}</li> }</ul>
          </div>
        } @else {
          <div class="empty-state">Select a post to view or run its AI quality review.</div>
        }
      </div>
    </div>
  `,
  styles: [`.rubric-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; font-size: 0.86rem; }`]
})
export class ReviewsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly posts = signal<PostSummary[]>([]);
  readonly latestReview = signal<AIReview | null>(null);

  ngOnInit(): void {
    this.api.getPosts(1, 30).subscribe(res => this.posts.set(res.items));
  }

  inspect(postId: string): void {
    this.api.getPost(postId).subscribe(d => this.latestReview.set(d.reviews[0] ?? null));
  }

  runReview(postId: string): void {
    this.api.runReview(postId).subscribe(rev => {
      this.latestReview.set(rev);
      this.toast.success(`Review completed: ${rev.overallScore}/100`);
      this.api.getPosts(1, 30).subscribe(res => this.posts.set(res.items));
    });
  }
}
