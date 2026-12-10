import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ApiService } from '../core/api.service';
import { SettingsOverview } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-azure-openai-settings-page',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Azure OpenAI Settings</h1>
        <p class="page-subtitle">Credentials are stored securely on the backend (Key Vault / Environment Variables) and never exposed to the browser.</p>
      </div>
      <button class="btn-primary" (click)="testConnection()" [disabled]="testing()">
        {{ testing() ? 'Testing...' : 'Test Connection' }}
      </button>
    </div>

    @if (overview(); as ov) {
      <div class="saas-card">
        <div class="saas-card-header">
          <h2 class="saas-card-title">Active AI Provider Status</h2>
          <span class="badge" [class.badge-success]="ov.azureOpenAIConfigured" [class.badge-warning]="!ov.azureOpenAIConfigured">
            {{ ov.azureOpenAIConfigured ? 'Azure OpenAI Live' : 'Local Deterministic Fallback Mode' }}
          </span>
        </div>
        <p>Active Deployment Name: <code class="mono">{{ ov.activeDeploymentName }}</code></p>
        @if (testResult(); as tr) {
          <div style="margin-top:12px;padding:12px;border-radius:8px;background:var(--bg-canvas);">
            <strong>Test Result:</strong> {{ tr.message }}
          </div>
        }
      </div>
    }
  `
})
export class AzureOpenAISettingsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly overview = signal<SettingsOverview | null>(null);
  readonly testResult = signal<{ connected: boolean; message: string; deployment: string } | null>(null);
  readonly testing = signal(false);

  ngOnInit(): void {
    this.api.getSettings().subscribe(ov => this.overview.set(ov));
  }

  testConnection(): void {
    this.testing.set(true);
    this.api.testOpenAI().subscribe({
      next: res => {
        this.testing.set(false);
        this.testResult.set(res);
        this.toast.info(res.message);
      },
      error: () => this.testing.set(false)
    });
  }
}
