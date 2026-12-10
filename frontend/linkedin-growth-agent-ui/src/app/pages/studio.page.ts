import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ContentPillar, PostDetail, PostSummary, PostVersion } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-studio-page',
  standalone: true,
  imports: [CommonModule, FormsModule, ReactiveFormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">AI Content Studio</h1>
        <p class="page-subtitle">Generate, refine, version, preview, and submit technical LinkedIn posts for approval.</p>
      </div>
      <div style="display:flex;gap:8px;flex-wrap:wrap;">
        <button class="btn-secondary" (click)="showGenerator.set(!showGenerator())">
          <span class="material-icons-round">auto_awesome</span> {{ showGenerator() ? 'Hide Generator' : 'New AI Post' }}
        </button>
      </div>
    </div>

    @if (showGenerator()) {
      <div class="saas-card" style="margin-bottom:20px;">
        <div class="saas-card-header"><h2 class="saas-card-title">Generate New LinkedIn Post</h2></div>
        <div class="grid-2">
          <div>
            <div class="form-field">
              <label>Topic / Engineering Prompt</label>
              <textarea class="form-control" [(ngModel)]="genPrompt" placeholder="e.g. Why idempotency keys and OutcomeUnknown states matter when integrating external APIs in .NET 10 workers"></textarea>
            </div>
          </div>
          <div>
            <div class="grid-2" style="gap:10px;">
              <div class="form-field">
                <label>Content Pillar</label>
                <select class="form-control" [(ngModel)]="genPillarId">
                  <option value="">Auto / None</option>
                  @for (p of pillars(); track p.id) { <option [value]="p.id">{{ p.name }}</option> }
                </select>
              </div>
              <div class="form-field">
                <label>Content Type</label>
                <select class="form-control" [(ngModel)]="genContentType">
                  <option value="EducationalTechnical">Educational Technical</option>
                  <option value="CSharpCodingTip">C# Coding Tip</option>
                  <option value="DotNetArchitecture">.NET Architecture</option>
                  <option value="MicroservicesConcept">Microservices Concept</option>
                  <option value="AzureTechnical">Azure Technical</option>
                  <option value="SystemDesign">System Design</option>
                  <option value="InterviewPreparation">Interview Preparation</option>
                  <option value="AiDotNet">AI + .NET</option>
                  <option value="RagImplementation">RAG Implementation</option>
                  <option value="EngineeringLesson">Engineering Lesson</option>
                  <option value="CareerDevelopment">Career Development</option>
                  <option value="TechnologyComparison">Technology Comparison</option>
                </select>
              </div>
              <div class="form-field">
                <label>Post Format</label>
                <select class="form-control" [(ngModel)]="genFormat">
                  <option value="ShortPost">Short Post</option>
                  <option value="MediumPost">Medium Post</option>
                  <option value="DetailedTechnicalPost">Detailed Technical Post</option>
                  <option value="QuestionBasedPost">Question-Based Post</option>
                  <option value="CarouselContent">Carousel Content</option>
                  <option value="EducationalInfographic">Educational Infographic</option>
                </select>
              </div>
              <div class="form-field" style="justify-content:flex-end;">
                <button class="btn-primary" [disabled]="generating() || !genPrompt.trim()" (click)="generate()">
                  <span class="material-icons-round">bolt</span>
                  {{ generating() ? 'Generating & Reviewing...' : 'Generate Draft + AI Review' }}
                </button>
              </div>
            </div>
          </div>
        </div>
      </div>
    }

    <div class="studio-split">
      <div class="saas-card posts-sidebar">
        <div class="saas-card-header"><h2 class="saas-card-title">Drafts & Posts ({{ posts().length }})</h2></div>
        @for (p of posts(); track p.id) {
          <div class="post-list-item" [class.selected]="selectedPost()?.id === p.id" (click)="selectPost(p.id)">
            <div style="font-weight:600;font-size:0.86rem;">{{ p.latestTitle }}</div>
            <div style="display:flex;justify-content:space-between;margin-top:6px;font-size:0.74rem;">
              <span class="badge">{{ p.status }}</span>
              <span style="color:var(--text-muted)">v{{ p.currentVersionNumber }} • {{ p.latestReviewScore ?? '—' }}/100</span>
            </div>
          </div>
        } @empty {
          <div class="empty-state">No posts yet. Generate your first post above!</div>
        }
      </div>

      <div class="studio-main">
        @if (selectedPost(); as post) {
          <div class="saas-card" style="margin-bottom:16px;">
            <div class="saas-card-header">
              <div>
                <span class="badge badge-info">{{ post.status }}</span>
                <span class="badge" style="margin-left:6px;">Version {{ post.currentVersionNumber }}</span>
                @if (post.hasValidActiveApproval) {
                  <span class="badge badge-success" style="margin-left:6px;">Approved & Hash-Verified</span>
                }
              </div>
              <div style="display:flex;gap:8px;flex-wrap:wrap;">
                <button class="btn-secondary" (click)="runAIReview()">Run AI Review</button>
                <button class="btn-secondary" (click)="submitApproval()">Submit for Approval</button>
                <button class="btn-primary" (click)="saveVersion()">Save New Version</button>
              </div>
            </div>

            <div class="transform-bar">
              <span style="font-size:0.78rem;color:var(--text-secondary);font-weight:600;">AI Refine:</span>
              @for (act of transformActions; track act.key) {
                <button class="btn-secondary" style="padding:5px 10px;font-size:0.76rem;" [disabled]="transforming()" (click)="transform(act.key)">
                  {{ act.label }}
                </button>
              }
            </div>

            <form [formGroup]="editForm">
              <div class="form-field"><label>Title</label><input class="form-control" formControlName="title" /></div>
              <div class="form-field"><label>Opening Hook</label><textarea class="form-control" style="min-height:68px;" formControlName="openingHook"></textarea></div>
              <div class="form-field"><label>Main Technical Content</label><textarea class="form-control" style="min-height:150px;" formControlName="mainContent"></textarea></div>
              <div class="form-field"><label>Practical Example / Code Snippet</label><textarea class="form-control mono" style="min-height:90px;" formControlName="practicalExample"></textarea></div>
              <div class="grid-2" style="gap:12px;">
                <div class="form-field"><label>Call to Action</label><input class="form-control" formControlName="callToAction" /></div>
                <div class="form-field"><label>Hashtags (comma-separated)</label><input class="form-control" formControlName="hashtagsText" /></div>
              </div>
              <div class="grid-2" style="gap:12px;">
                <div class="form-field"><label>Target Audience</label><input class="form-control" formControlName="targetAudience" /></div>
                <div class="form-field"><label>Change Summary</label><input class="form-control" formControlName="changeSummary" /></div>
              </div>
            </form>
          </div>

          <div class="grid-2">
            <div class="saas-card">
              <div class="saas-card-header">
                <h2 class="saas-card-title">LinkedIn Feed Preview</h2>
                <button class="btn-secondary" (click)="copyPreview()">Copy Post Text</button>
              </div>
              <div class="linkedin-preview">
                <div class="lp-header">
                  <div class="lp-avatar">B</div>
                  <div>
                    <div style="font-weight:700;font-size:0.9rem;">Senior Full Stack .NET Developer / Technical Lead</div>
                    <div style="font-size:0.75rem;color:var(--text-muted)">AI + .NET Application Engineering • Just now</div>
                  </div>
                </div>
                <pre class="lp-body">{{ buildLivePreview() }}</pre>
              </div>
            </div>

            <div class="saas-card">
              <div class="saas-card-header"><h2 class="saas-card-title">Version History & Hash Audit ({{ post.versions.length }})</h2></div>
              @for (v of post.versions; track v.id) {
                <div class="ver-row" (click)="loadVersionIntoEditor(v)">
                  <div style="display:flex;justify-content:space-between;">
                    <strong>v{{ v.versionNumber }} — {{ v.changeSummary }}</strong>
                    <span class="mono" style="font-size:0.72rem;color:var(--accent-primary)">{{ v.contentHash.slice(0, 12) }}</span>
                  </div>
                  <div style="font-size:0.76rem;color:var(--text-muted);margin-top:4px;">{{ v.createdAtUtc | date:'medium' }}</div>
                </div>
              }
            </div>
          </div>
        } @else {
          <div class="saas-card empty-state">Select a post from the left list or click <strong>New AI Post</strong> to begin.</div>
        }
      </div>
    </div>
  `,
  styles: [`
    .studio-split { display: grid; grid-template-columns: 300px 1fr; gap: 20px; align-items: start; }
    .posts-sidebar { max-height: 75vh; overflow-y: auto; }
    .post-list-item {
      padding: 12px; border: 1px solid var(--border-subtle); border-radius: 8px;
      margin-bottom: 10px; cursor: pointer; transition: border-color 0.15s ease;
    }
    .post-list-item:hover, .post-list-item.selected { border-color: var(--accent-primary); background: var(--bg-hover); }
    .transform-bar { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; margin-bottom: 16px; padding-bottom: 12px; border-bottom: 1px solid var(--border-subtle); }
    .linkedin-preview { background: var(--bg-canvas); border: 1px solid var(--border-subtle); border-radius: 10px; padding: 16px; }
    .lp-header { display: flex; gap: 10px; align-items: center; margin-bottom: 12px; }
    .lp-avatar { width: 40px; height: 40px; border-radius: 50%; background: #0a66c2; color: #fff; font-weight: 700; display: grid; place-items: center; }
    .lp-body { white-space: pre-wrap; font-family: inherit; font-size: 0.875rem; line-height: 1.55; margin: 0; color: var(--text-primary); }
    .ver-row { padding: 10px; border-bottom: 1px solid var(--border-subtle); cursor: pointer; }
    .ver-row:hover { background: var(--bg-hover); }
    @media (max-width: 980px) { .studio-split { grid-template-columns: 1fr; } }
  `]
})
export class StudioPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly posts = signal<PostSummary[]>([]);
  readonly pillars = signal<ContentPillar[]>([]);
  readonly selectedPost = signal<PostDetail | null>(null);
  readonly showGenerator = signal(true);
  readonly generating = signal(false);
  readonly transforming = signal(false);

  genPrompt = '';
  genPillarId = '';
  genContentType = 'EducationalTechnical';
  genFormat = 'MediumPost';

  readonly transformActions = [
    { key: 'ImproveHook', label: 'Improve Hook' },
    { key: 'Expand', label: 'Expand' },
    { key: 'Shorten', label: 'Shorten' },
    { key: 'AddExamples', label: 'Add Examples' },
    { key: 'SimplifyTechnical', label: 'Simplify' },
    { key: 'CorrectGrammar', label: 'Fix Grammar' },
    { key: 'Regenerate', label: 'Regenerate' }
  ];

  readonly editForm = this.fb.group({
    title: ['', Validators.required],
    openingHook: ['', Validators.required],
    mainContent: ['', Validators.required],
    practicalExample: [''],
    callToAction: [''],
    hashtagsText: [''],
    targetAudience: [''],
    changeSummary: ['Edited in Content Studio']
  });

  ngOnInit(): void {
    this.api.getPillars().subscribe(p => this.pillars.set(p));
    this.loadPosts();
    const routeId = this.route.snapshot.paramMap.get('id');
    if (routeId) {
      this.selectPost(routeId);
      this.showGenerator.set(false);
    }
  }

  loadPosts(): void {
    this.api.getPosts(1, 30).subscribe(res => this.posts.set(res.items));
  }

  selectPost(id: string): void {
    this.api.getPost(id).subscribe(detail => {
      this.selectedPost.set(detail);
      if (detail.currentVersion) this.loadVersionIntoEditor(detail.currentVersion, detail.hashtags);
    });
  }

  loadVersionIntoEditor(v: PostVersion, tags?: string[]): void {
    const hashtags = tags ?? this.selectedPost()?.hashtags ?? [];
    this.editForm.patchValue({
      title: v.title,
      openingHook: v.openingHook,
      mainContent: v.mainContent,
      practicalExample: v.practicalExample,
      callToAction: v.callToAction,
      hashtagsText: hashtags.join(', '),
      targetAudience: v.targetAudience,
      changeSummary: `Edited from v${v.versionNumber}`
    });
  }

  generate(): void {
    this.generating.set(true);
    this.api.generatePost({
      topicOrPrompt: this.genPrompt,
      contentPillarId: this.genPillarId || undefined,
      contentType: this.genContentType,
      format: this.genFormat,
      autoRunReview: true
    }).subscribe({
      next: detail => {
        this.generating.set(false);
        this.selectedPost.set(detail);
        if (detail.currentVersion) this.loadVersionIntoEditor(detail.currentVersion, detail.hashtags);
        this.loadPosts();
        this.toast.success('Draft generated and AI-reviewed.');
        this.router.navigate(['/studio', detail.id]);
      },
      error: () => this.generating.set(false)
    });
  }

  saveVersion(): void {
    const post = this.selectedPost();
    if (!post || this.editForm.invalid) return;
    const v = this.editForm.getRawValue();
    this.api.updatePost(post.id, {
      title: v.title,
      openingHook: v.openingHook,
      mainContent: v.mainContent,
      practicalExample: v.practicalExample ?? '',
      callToAction: v.callToAction ?? '',
      suggestedVisual: post.currentVersion?.suggestedVisual ?? '',
      sourceUrls: post.currentVersion?.sourceUrls ?? [],
      targetAudience: v.targetAudience ?? '',
      hashtags: (v.hashtagsText ?? '').split(',').map(x => x.trim()).filter(Boolean),
      changeSummary: v.changeSummary ?? 'Updated in studio'
    }).subscribe(updated => {
      this.selectedPost.set(updated);
      if (updated.currentVersion) this.loadVersionIntoEditor(updated.currentVersion, updated.hashtags);
      this.loadPosts();
      this.toast.success(`Saved version v${updated.currentVersionNumber}.`);
    });
  }

  transform(action: string): void {
    const post = this.selectedPost();
    if (!post) return;
    this.transforming.set(true);
    this.api.transformPost(post.id, action).subscribe({
      next: updated => {
        this.transforming.set(false);
        this.selectedPost.set(updated);
        if (updated.currentVersion) this.loadVersionIntoEditor(updated.currentVersion, updated.hashtags);
        this.loadPosts();
        this.toast.success(`Created v${updated.currentVersionNumber} via ${action}.`);
      },
      error: () => this.transforming.set(false)
    });
  }

  runAIReview(): void {
    const post = this.selectedPost();
    if (!post) return;
    this.api.runReview(post.id).subscribe(rev => {
      this.toast.success(`AI Score: ${rev.overallScore}/100`);
      this.selectPost(post.id);
      this.loadPosts();
    });
  }

  submitApproval(): void {
    const post = this.selectedPost();
    if (!post) return;
    this.api.submitForApproval(post.id).subscribe(updated => {
      this.selectedPost.set(updated);
      this.loadPosts();
      this.toast.success('Submitted to Pending Approvals queue.');
    });
  }

  buildLivePreview(): string {
    const v = this.editForm.getRawValue();
    const tags = (v.hashtagsText ?? '').split(',').map(t => t.trim()).filter(Boolean).map(t => t.startsWith('#') ? t : `#${t}`).join(' ');
    return [v.openingHook, v.mainContent, v.practicalExample, v.callToAction, tags].filter(Boolean).join('\n\n');
  }

  copyPreview(): void {
    navigator.clipboard?.writeText(this.buildLivePreview());
    this.toast.success('LinkedIn post copied to clipboard.');
  }
}
