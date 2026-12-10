import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { PromptTemplate } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-prompts-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Prompt Management</h1>
        <p class="page-subtitle">Versioned system and user prompt templates used by the AI engines.</p>
      </div>
    </div>

    @for (t of templates(); track t.id) {
      <div class="saas-card" style="margin-bottom:16px;">
        <div class="saas-card-header">
          <div>
            <strong>{{ t.name }}</strong>
            <span class="badge" style="margin-left:8px;">{{ t.key }} • v{{ t.version }}</span>
          </div>
          <button class="btn-primary" (click)="save(t)">Save Version</button>
        </div>
        <div class="form-field"><label>System Prompt</label><textarea class="form-control" [(ngModel)]="t.systemPrompt"></textarea></div>
        <div class="form-field"><label>User Prompt Template</label><textarea class="form-control mono" [(ngModel)]="t.userPromptTemplate"></textarea></div>
        <div class="grid-2" style="gap:12px;">
          <div class="form-field"><label>Temperature</label><input type="number" step="0.05" class="form-control" [(ngModel)]="t.temperature" /></div>
          <div class="form-field"><label>Max Tokens</label><input type="number" class="form-control" [(ngModel)]="t.maxTokens" /></div>
        </div>
      </div>
    }
  `
})
export class PromptsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly templates = signal<PromptTemplate[]>([]);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.api.getPromptTemplates().subscribe(list => this.templates.set(list));
  }

  save(t: PromptTemplate): void {
    this.api.upsertPromptTemplate(t).subscribe(() => {
      this.toast.success(`Prompt '${t.name}' saved.`);
      this.load();
    });
  }
}
