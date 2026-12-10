import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { ThemeService } from '../core/theme.service';

interface NavGroup {
  label: string;
  items: { path: string; label: string; icon: string }[];
}

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [CommonModule, RouterModule, RouterOutlet],
  template: `
    <div class="shell-layout" [class.sidebar-collapsed]="collapsed()">
      <aside class="sidebar">
        <div class="brand-row">
          <div class="brand-mark">in</div>
          @if (!collapsed()) {
            <div class="brand-text">
              <div class="brand-name">GrowthAgent AI</div>
              <div class="brand-sub">Human-in-the-Loop</div>
            </div>
          }
          <button class="icon-btn" (click)="collapsed.set(!collapsed())" title="Toggle sidebar">
            <span class="material-icons-round">{{ collapsed() ? 'chevron_right' : 'chevron_left' }}</span>
          </button>
        </div>

        <nav class="nav-scroll">
          @for (group of navGroups; track group.label) {
            @if (!collapsed()) {
              <div class="nav-group-label">{{ group.label }}</div>
            }
            @for (item of group.items; track item.path) {
              <a class="nav-link" [routerLink]="item.path" routerLinkActive="active" [title]="item.label">
                <span class="material-icons-round nav-icon">{{ item.icon }}</span>
                @if (!collapsed()) {
                  <span>{{ item.label }}</span>
                }
              </a>
            }
          }
        </nav>

        <div class="sidebar-footer">
          <button class="btn-secondary full-w" (click)="theme.toggle()">
            <span class="material-icons-round">{{ theme.mode() === 'dark' ? 'light_mode' : 'dark_mode' }}</span>
            @if (!collapsed()) {
              <span>{{ theme.mode() === 'dark' ? 'Light Theme' : 'Dark Theme' }}</span>
            }
          </button>
          <button class="btn-secondary full-w" (click)="auth.logout()">
            <span class="material-icons-round">logout</span>
            @if (!collapsed()) {
              <span>Sign Out</span>
            }
          </button>
        </div>
      </aside>

      <div class="main-area">
        <header class="top-bar">
          <div class="top-bar-left">
            <button class="mobile-menu-btn icon-btn" (click)="collapsed.set(!collapsed())">
              <span class="material-icons-round">menu</span>
            </button>
            <span class="safety-pill">
              <span class="material-icons-round" style="font-size:15px">verified_user</span>
              Manual Approval Mandatory • Zero Auto-Engagement
            </span>
          </div>
          <div class="user-pill">
            <span class="avatar">{{ auth.currentUserName().charAt(0) }}</span>
            <div class="user-meta">
              <div class="u-name">{{ auth.currentUserName() }}</div>
              <div class="u-email">{{ auth.currentUserEmail() }}</div>
            </div>
          </div>
        </header>

        <main class="content-viewport">
          <router-outlet />
        </main>
      </div>
    </div>
  `,
  styles: [`
    .shell-layout { display: flex; min-height: 100vh; background: var(--bg-canvas); }
    .sidebar {
      width: 260px; flex-shrink: 0; background: var(--bg-surface);
      border-right: 1px solid var(--border-subtle); display: flex; flex-direction: column;
      transition: width 0.2s ease;
    }
    .shell-layout.sidebar-collapsed .sidebar { width: 74px; }
    .brand-row {
      display: flex; align-items: center; gap: 10px; padding: 16px 14px;
      border-bottom: 1px solid var(--border-subtle);
    }
    .brand-mark {
      width: 34px; height: 34px; border-radius: 8px; flex-shrink: 0;
      background: linear-gradient(135deg, #0a66c2, #38bdf8); color: #fff;
      font-weight: 800; display: grid; place-items: center; font-size: 1rem;
    }
    .brand-text { flex: 1; min-width: 0; }
    .brand-name { font-weight: 700; font-size: 0.95rem; }
    .brand-sub { font-size: 0.72rem; color: var(--text-muted); }
    .icon-btn {
      background: transparent; border: none; color: var(--text-secondary);
      cursor: pointer; border-radius: 6px; padding: 4px; display: grid; place-items: center;
    }
    .icon-btn:hover { background: var(--bg-hover); color: var(--text-primary); }
    .nav-scroll { flex: 1; overflow-y: auto; padding: 10px 8px; }
    .nav-group-label {
      font-size: 0.68rem; font-weight: 700; text-transform: uppercase;
      letter-spacing: 0.06em; color: var(--text-muted); padding: 12px 10px 4px;
    }
    .nav-link {
      display: flex; align-items: center; gap: 10px; padding: 9px 10px;
      border-radius: 8px; color: var(--text-secondary); text-decoration: none;
      font-size: 0.85rem; font-weight: 500; margin-bottom: 2px; transition: all 0.15s ease;
    }
    .nav-link:hover { background: var(--bg-hover); color: var(--text-primary); }
    .nav-link.active {
      background: rgba(14, 165, 233, 0.14); color: var(--accent-primary); font-weight: 600;
    }
    .nav-icon { font-size: 19px; flex-shrink: 0; }
    .sidebar-footer {
      padding: 12px 8px; border-top: 1px solid var(--border-subtle);
      display: flex; flex-direction: column; gap: 8px;
    }
    .full-w { width: 100%; justify-content: center; }
    .main-area { flex: 1; min-width: 0; display: flex; flex-direction: column; }
    .top-bar {
      height: 60px; background: var(--bg-surface); border-bottom: 1px solid var(--border-subtle);
      padding: 0 24px; display: flex; align-items: center; justify-content: space-between;
    }
    .top-bar-left { display: flex; align-items: center; gap: 12px; }
    .mobile-menu-btn { display: none; }
    .safety-pill {
      display: inline-flex; align-items: center; gap: 6px; font-size: 0.76rem; font-weight: 600;
      padding: 4px 12px; border-radius: 999px; background: rgba(16, 185, 129, 0.12);
      color: var(--accent-success); border: 1px solid rgba(16, 185, 129, 0.3);
    }
    .user-pill { display: flex; align-items: center; gap: 10px; }
    .avatar {
      width: 32px; height: 32px; border-radius: 50%; background: var(--accent-linkedin);
      color: #fff; font-weight: 700; display: grid; place-items: center; font-size: 0.85rem;
    }
    .u-name { font-size: 0.85rem; font-weight: 600; }
    .u-email { font-size: 0.72rem; color: var(--text-muted); }
    .content-viewport { padding: 24px; max-width: 1440px; width: 100%; margin: 0 auto; }
    @media (max-width: 900px) {
      .mobile-menu-btn { display: grid; }
      .safety-pill { display: none; }
      .content-viewport { padding: 16px; }
    }
  `]
})
export class ShellComponent {
  readonly auth = inject(AuthService);
  readonly theme = inject(ThemeService);
  readonly collapsed = signal(false);

  readonly navGroups: NavGroup[] = [
    {
      label: 'Workspace',
      items: [
        { path: '/dashboard', label: 'Dashboard', icon: 'space_dashboard' },
        { path: '/profile', label: 'Professional Profile', icon: 'badge' },
        { path: '/strategy', label: 'Content Strategy', icon: 'pie_chart' }
      ]
    },
    {
      label: 'AI Research & Studio',
      items: [
        { path: '/research', label: 'Research Topics', icon: 'travel_explore' },
        { path: '/ideas', label: 'Content Ideas', icon: 'lightbulb' },
        { path: '/studio', label: 'AI Content Studio', icon: 'edit_note' },
        { path: '/visuals', label: 'Visual Generator', icon: 'architecture' },
        { path: '/reviews', label: 'AI Quality Review', icon: 'fact_check' }
      ]
    },
    {
      label: 'Approval & Publishing',
      items: [
        { path: '/approvals', label: 'Pending Approvals', icon: 'approval' },
        { path: '/calendar', label: 'Publishing Calendar', icon: 'calendar_month' },
        { path: '/history', label: 'Publishing History', icon: 'history' }
      ]
    },
    {
      label: 'Growth & Career',
      items: [
        { path: '/analytics', label: 'Analytics', icon: 'bar_chart' },
        { path: '/recommendations', label: 'Growth Recommendations', icon: 'auto_awesome' },
        { path: '/jobs', label: 'Job Intelligence', icon: 'work' }
      ]
    },
    {
      label: 'Configuration',
      items: [
        { path: '/settings/linkedin', label: 'LinkedIn Integration', icon: 'link' },
        { path: '/settings/azure-openai', label: 'Azure OpenAI', icon: 'psychology' },
        { path: '/settings/prompts', label: 'Prompt Management', icon: 'tune' },
        { path: '/settings/general', label: 'General Settings', icon: 'settings' }
      ]
    }
  ];
}
