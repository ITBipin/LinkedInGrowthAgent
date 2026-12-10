import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { ApiService } from '../core/api.service';
import { LinkedInStatus } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-linkedin-settings-page',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">LinkedIn Integration Settings</h1>
        <p class="page-subtitle">Official OAuth 2.0 Authorization Code integration with full Manual Publishing fallback.</p>
      </div>
    </div>

    @if (status(); as s) {
      <div class="saas-card">
        <div class="saas-card-header">
          <h2 class="saas-card-title">Connection Status</h2>
          <span class="badge" [class.badge-success]="s.isConnected" [class.badge-warning]="!s.isConnected">
            {{ s.isConnected ? 'Connected' : 'Not Connected' }}
          </span>
        </div>

        <p style="font-size:0.88rem;color:var(--text-secondary);">
          Developer API Configured: <strong>{{ s.isApiConfigured ? 'Yes' : 'No (configure LinkedIn:ClientId & ClientSecret)' }}</strong><br/>
          Manual Publishing Fallback: <strong>{{ s.manualFallbackAvailable ? 'Active & Ready' : 'Unavailable' }}</strong>
        </p>

        @if (s.isConnected) {
          <div style="margin:14px 0;padding:12px;border-radius:8px;background:var(--bg-canvas);">
            <div><strong>Member:</strong> {{ s.memberName }} ({{ s.memberEmail || s.memberId }})</div>
            <div style="font-size:0.8rem;color:var(--text-muted)">Scopes: {{ s.scopes }} • Token expires: {{ s.tokenExpiresAtUtc | date:'medium' }}</div>
          </div>
          <button class="btn-danger" (click)="disconnect()">Disconnect LinkedIn</button>
        } @else {
          <button class="btn-primary" [disabled]="!s.isApiConfigured" (click)="connect()">Connect LinkedIn Account (OAuth 2.0)</button>
        }
      </div>
    }
  `
})
export class LinkedInSettingsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly status = signal<LinkedInStatus | null>(null);

  ngOnInit(): void {
    const code = this.route.snapshot.queryParamMap.get('code');
    const state = this.route.snapshot.queryParamMap.get('state') ?? 'state';
    if (code) {
      this.api.completeLinkedInCallback(code, state).subscribe(s => {
        this.status.set(s);
        this.toast.success('LinkedIn account connected!');
        this.router.navigate(['/settings/linkedin']);
      });
    } else {
      this.load();
    }
  }

  load(): void {
    this.api.getLinkedInStatus().subscribe(s => this.status.set(s));
  }

  connect(): void {
    this.api.getLinkedInConnectUrl().subscribe(url => {
      window.location.href = url;
    });
  }

  disconnect(): void {
    this.api.disconnectLinkedIn().subscribe(() => {
      this.toast.info('LinkedIn disconnected.');
      this.load();
    });
  }
}
