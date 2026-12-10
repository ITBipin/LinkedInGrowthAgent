import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-login-page',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  template: `
    <div class="auth-backdrop">
      <div class="auth-card saas-card">
        <div class="auth-brand">
          <div class="brand-mark">in</div>
          <div>
            <h1>LinkedIn AI Growth Agent</h1>
            <p>AI-assisted technical branding with strict human approval</p>
          </div>
        </div>

        <div class="mode-tabs">
          <button type="button" [class.active]="mode() === 'login'" (click)="mode.set('login')">Sign In</button>
          <button type="button" [class.active]="mode() === 'register'" (click)="mode.set('register')">Create Account</button>
        </div>

        <form [formGroup]="form" (ngSubmit)="submit()">
          @if (mode() === 'register') {
            <div class="form-field">
              <label>Full Name</label>
              <input class="form-control" formControlName="fullName" placeholder="Bipin Kumar" />
            </div>
          }
          <div class="form-field">
            <label>Email</label>
            <input class="form-control" type="email" formControlName="email" placeholder="admin@linkedingrowthagent.local" />
          </div>
          <div class="form-field">
            <label>Password</label>
            <input class="form-control" type="password" formControlName="password" placeholder="••••••••" />
          </div>

          <button class="btn-primary submit-btn" type="submit" [disabled]="loading()">
            {{ loading() ? 'Authenticating...' : (mode() === 'login' ? 'Sign In to Workspace' : 'Create Workspace Account') }}
          </button>
        </form>

        <div class="seed-hint">
          Default seeded account: <code>admin@linkedingrowthagent.local</code> / <code>ChangeMe!123456</code>
          <button type="button" class="link-btn" (click)="fillDemo()">Fill seeded credentials</button>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .auth-backdrop {
      min-height: 100vh; display: grid; place-items: center; padding: 20px;
      background: radial-gradient(circle at top right, rgba(14, 165, 233, 0.16), transparent 45%), var(--bg-canvas);
    }
    .auth-card { width: 100%; max-width: 440px; padding: 28px; }
    .auth-brand { display: flex; align-items: center; gap: 14px; margin-bottom: 20px; }
    .brand-mark {
      width: 44px; height: 44px; border-radius: 10px; flex-shrink: 0;
      background: linear-gradient(135deg, #0a66c2, #38bdf8); color: #fff;
      font-weight: 800; font-size: 1.25rem; display: grid; place-items: center;
    }
    h1 { margin: 0; font-size: 1.25rem; }
    .auth-brand p { margin: 4px 0 0; font-size: 0.8rem; color: var(--text-secondary); }
    .mode-tabs { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; margin-bottom: 18px; }
    .mode-tabs button {
      background: var(--bg-canvas); border: 1px solid var(--border-subtle); color: var(--text-secondary);
      padding: 8px; border-radius: 8px; font-weight: 600; cursor: pointer;
    }
    .mode-tabs button.active {
      background: rgba(14, 165, 233, 0.15); border-color: var(--accent-primary); color: var(--accent-primary);
    }
    .submit-btn { width: 100%; justify-content: center; padding: 11px; margin-top: 6px; }
    .seed-hint {
      margin-top: 18px; padding: 10px 12px; border-radius: 8px; font-size: 0.78rem;
      background: var(--bg-surface-elevated); color: var(--text-secondary); line-height: 1.5;
    }
    .link-btn {
      display: block; margin-top: 6px; background: none; border: none; padding: 0;
      color: var(--accent-primary); cursor: pointer; font-weight: 600; font-size: 0.78rem;
    }
  `]
})
export class LoginPage {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly mode = signal<'login' | 'register'>('login');
  readonly loading = signal(false);

  readonly form = this.fb.group({
    fullName: [''],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]]
  });

  fillDemo(): void {
    this.mode.set('login');
    this.form.patchValue({
      email: 'admin@linkedingrowthagent.local',
      password: 'ChangeMe!123456'
    });
  }

  submit(): void {
    if (this.form.invalid) {
      this.toast.error('Please enter a valid email and password (8+ characters).');
      return;
    }
    const { email, password, fullName } = this.form.getRawValue();
    this.loading.set(true);

    const obs = this.mode() === 'login'
      ? this.auth.login(email!, password!)
      : this.auth.register(email!, password!, fullName || 'Technical Lead');

    obs.subscribe({
      next: () => {
        this.loading.set(false);
        this.toast.success('Welcome back!');
        this.router.navigate(['/dashboard']);
      },
      error: () => this.loading.set(false)
    });
  }
}
