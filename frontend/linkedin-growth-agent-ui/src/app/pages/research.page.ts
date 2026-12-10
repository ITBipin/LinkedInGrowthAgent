import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ResearchTopic } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-research-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">AI Research Engine</h1>
        <p class="page-subtitle">Discover verified topics from Microsoft .NET Blog, Azure Blog, Microsoft Learn & GitHub Engineering.</p>
      </div>
      <div style="display:flex;gap:10px;">
        <input class="form-control" style="width:220px;" [(ngModel)]="focusKeyword" placeholder="Optional keyword (e.g. .NET 10)" />
        <button class="btn-primary" (click)="discover()" [disabled]="discovering()">
          <span class="material-icons-round">travel_explore</span>
          {{ discovering() ? 'Discovering...' : 'Discover New Topics' }}
        </button>
      </div>
    </div>

    @if (topics().length === 0) {
      <div class="saas-card empty-state">
        No research topics cached yet. Click <strong>Discover New Topics</strong> to fetch and score public technical articles.
      </div>
    } @else {
      <div class="grid-2">
        @for (t of topics(); track t.id) {
          <div class="saas-card">
            <div class="saas-card-header">
              <span class="badge badge-info">{{ t.sourceName }}</span>
              <span class="badge badge-success">Relevance {{ t.relevanceScore }}%</span>
            </div>
            <h3 style="margin:0 0 8px;font-size:1.05rem;">{{ t.title }}</h3>
            <p style="font-size:0.85rem;color:var(--text-secondary);line-height:1.5;">{{ t.summary }}</p>
            @if (t.suggestedPostAngles.length) {
              <div style="margin:10px 0;font-size:0.8rem;color:var(--text-muted);">
                <strong>Suggested Angles:</strong>
                <ul style="margin:4px 0 0;padding-left:18px;">
                  @for (a of t.suggestedPostAngles; track a) { <li>{{ a }}</li> }
                </ul>
              </div>
            }
            <div style="display:flex;justify-content:space-between;align-items:center;margin-top:12px;">
              <a [href]="t.sourceUrl" target="_blank" rel="noopener" style="font-size:0.8rem;color:var(--accent-primary)">Read Original Source ↗</a>
              <button class="btn-secondary" (click)="createIdeas(t.id)">Generate Content Ideas</button>
            </div>
          </div>
        }
      </div>
    }
  `
})
export class ResearchPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  readonly topics = signal<ResearchTopic[]>([]);
  readonly discovering = signal(false);
  focusKeyword = '';

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.api.getTopics().subscribe(res => this.topics.set(res.items));
  }

  discover(): void {
    this.discovering.set(true);
    this.api.discoverTopics(this.focusKeyword || undefined).subscribe({
      next: added => {
        this.discovering.set(false);
        this.toast.success(`Discovered ${added.length} new unique topics.`);
        this.load();
      },
      error: () => this.discovering.set(false)
    });
  }

  createIdeas(topicId: string): void {
    this.api.generateIdeas(topicId, 3).subscribe(ideas => {
      this.toast.success(`Generated ${ideas.length} content ideas.`);
      this.router.navigate(['/ideas']);
    });
  }
}
