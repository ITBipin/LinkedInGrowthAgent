import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { ApiService } from '../core/api.service';
import { MediaAsset } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-visuals-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">AI Visual & Architecture Diagram Generator</h1>
        <p class="page-subtitle">Deterministic editable SVG diagrams for technical clarity, plus AI illustration support.</p>
      </div>
    </div>

    <div class="saas-card" style="margin-bottom:20px;">
      <div class="grid-2">
        <div>
          <div class="form-field"><label>Diagram / Visual Title</label><input class="form-control" [(ngModel)]="title" /></div>
          <div class="form-field"><label>Visual Description / Prompt</label><textarea class="form-control" [(ngModel)]="prompt"></textarea></div>
        </div>
        <div>
          <div class="form-field">
            <label>Asset Type</label>
            <select class="form-control" [(ngModel)]="assetType">
              <option value="Diagram">Architecture Diagram (Deterministic SVG)</option>
              <option value="Infographic">Technical Infographic</option>
              <option value="CarouselSlide">LinkedIn Carousel Slide</option>
              <option value="Illustration">Coding Concept Illustration</option>
            </select>
          </div>
          <div class="form-field">
            <label>Architecture Nodes (comma-separated)</label>
            <input class="form-control" [(ngModel)]="nodesText" />
          </div>
          <button class="btn-primary" [disabled]="generating()" (click)="generate()">
            <span class="material-icons-round">architecture</span>
            {{ generating() ? 'Generating...' : 'Generate Visual Asset' }}
          </button>
        </div>
      </div>
    </div>

    <div class="grid-2">
      @for (a of assets(); track a.id) {
        <div class="saas-card">
          <div class="saas-card-header">
            <span class="badge badge-info">{{ a.assetType }}</span>
            <div style="display:flex;gap:8px;">
              <a [href]="a.publicUrl" [download]="a.fileName" class="btn-secondary">Download</a>
              <button class="btn-danger" (click)="remove(a.id)">Delete</button>
            </div>
          </div>
          @if (a.svgSource) {
            <div class="svg-preview" [innerHTML]="sanitize(a.svgSource)"></div>
          } @else {
            <img [src]="a.publicUrl" [alt]="a.fileName" style="width:100%;border-radius:8px;" />
          }
          <div style="font-size:0.78rem;color:var(--text-muted);margin-top:8px;">{{ a.fileName }} • {{ a.promptUsed }}</div>
        </div>
      } @empty {
        <div class="saas-card empty-state">No visuals generated yet.</div>
      }
    </div>
  `,
  styles: [`
    .svg-preview { border-radius: 8px; overflow: hidden; border: 1px solid var(--border-subtle); }
    .svg-preview ::ng-deep svg { width: 100%; height: auto; display: block; }
  `]
})
export class VisualsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly sanitizer = inject(DomSanitizer);

  readonly assets = signal<MediaAsset[]>([]);
  readonly generating = signal(false);

  title = 'Outbox & Idempotent Publishing Architecture';
  prompt = 'Clean Architecture flow from Angular UI to .NET 10 API, Human Approval Gate, and Hangfire Worker';
  assetType = 'Diagram';
  nodesText = 'Angular 21 UI, .NET 10 CQRS API, Human Approval Gate, Hangfire Worker, LinkedIn API / Manual';

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.api.getVisuals().subscribe(list => this.assets.set(list));
  }

  generate(): void {
    this.generating.set(true);
    this.api.generateVisual({
      assetType: this.assetType,
      title: this.title,
      prompt: this.prompt,
      diagramNodes: this.nodesText.split(',').map(x => x.trim()).filter(Boolean),
      preferDeterministicDiagram: this.assetType !== 'Illustration'
    }).subscribe({
      next: () => {
        this.generating.set(false);
        this.toast.success('Visual generated and stored.');
        this.load();
      },
      error: () => this.generating.set(false)
    });
  }

  remove(id: string): void {
    this.api.deleteVisual(id).subscribe(() => {
      this.toast.success('Visual deleted.');
      this.load();
    });
  }

  sanitize(svg: string): SafeHtml {
    return this.sanitizer.bypassSecurityTrustHtml(svg);
  }
}
