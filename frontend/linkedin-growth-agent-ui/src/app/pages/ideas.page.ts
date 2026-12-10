import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ContentIdea } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-ideas-page',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Content Ideas Backlog</h1>
        <p class="page-subtitle">Turn curated technical angles into reviewed LinkedIn post drafts.</p>
      </div>
    </div>

    @if (ideas().length === 0) {
      <div class="saas-card empty-state">
        No content ideas yet. Generate ideas from any topic in Research Topics.
      </div>
    } @else {
      <div class="grid-2">
        @for (idea of ideas(); track idea.id) {
          <div class="saas-card">
            <div class="saas-card-header">
              <span class="badge badge-info">{{ idea.format }}</span>
              <span class="badge">{{ idea.status }}</span>
            </div>
            <h3 style="margin:0 0 8px;">{{ idea.title }}</h3>
            <p style="font-size:0.85rem;color:var(--text-secondary);">{{ idea.angle }}</p>
            <div style="display:flex;justify-content:space-between;align-items:center;margin-top:14px;">
              <span style="font-size:0.78rem;color:var(--text-muted)">Audience: {{ idea.targetAudience }}</span>
              <button class="btn-primary" [disabled]="generatingId() === idea.id" (click)="draftFromIdea(idea)">
                {{ generatingId() === idea.id ? 'Drafting...' : 'Draft in Studio' }}
              </button>
            </div>
          </div>
        }
      </div>
    }
  `
})
export class IdeasPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly ideas = signal<ContentIdea[]>([]);
  readonly generatingId = signal<string | null>(null);

  ngOnInit(): void {
    this.api.getIdeas().subscribe(res => this.ideas.set(res.items));
  }

  draftFromIdea(idea: ContentIdea): void {
    this.generatingId.set(idea.id);
    this.api.generatePost({
      topicOrPrompt: `${idea.title}\nAngle: ${idea.angle}`,
      contentPillarId: idea.contentPillarId,
      contentIdeaId: idea.id,
      researchTopicId: idea.researchTopicId,
      contentType: idea.contentType,
      format: idea.format,
      targetAudienceOverride: idea.targetAudience,
      autoRunReview: true
    }).subscribe({
      next: post => {
        this.generatingId.set(null);
        this.toast.success('Draft generated & AI reviewed.');
        this.router.navigate(['/studio', post.id]);
      },
      error: () => this.generatingId.set(null)
    });
  }
}
