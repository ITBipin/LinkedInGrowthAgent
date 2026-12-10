import { Routes } from '@angular/router';
import { authGuard } from './core/auth.guard';
import { ShellComponent } from './layout/shell.component';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./pages/login.page').then(m => m.LoginPage)
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', loadComponent: () => import('./pages/dashboard.page').then(m => m.DashboardPage) },
      { path: 'profile', loadComponent: () => import('./pages/profile.page').then(m => m.ProfilePage) },
      { path: 'strategy', loadComponent: () => import('./pages/strategy.page').then(m => m.StrategyPage) },
      { path: 'research', loadComponent: () => import('./pages/research.page').then(m => m.ResearchPage) },
      { path: 'ideas', loadComponent: () => import('./pages/ideas.page').then(m => m.IdeasPage) },
      { path: 'studio', loadComponent: () => import('./pages/studio.page').then(m => m.StudioPage) },
      { path: 'studio/:id', loadComponent: () => import('./pages/studio.page').then(m => m.StudioPage) },
      { path: 'visuals', loadComponent: () => import('./pages/visuals.page').then(m => m.VisualsPage) },
      { path: 'reviews', loadComponent: () => import('./pages/reviews.page').then(m => m.ReviewsPage) },
      { path: 'approvals', loadComponent: () => import('./pages/approvals.page').then(m => m.ApprovalsPage) },
      { path: 'calendar', loadComponent: () => import('./pages/calendar.page').then(m => m.CalendarPage) },
      { path: 'history', loadComponent: () => import('./pages/history.page').then(m => m.HistoryPage) },
      { path: 'analytics', loadComponent: () => import('./pages/analytics.page').then(m => m.AnalyticsPage) },
      { path: 'recommendations', loadComponent: () => import('./pages/recommendations.page').then(m => m.RecommendationsPage) },
      { path: 'jobs', loadComponent: () => import('./pages/jobs.page').then(m => m.JobsPage) },
      { path: 'settings/linkedin', loadComponent: () => import('./pages/linkedin-settings.page').then(m => m.LinkedInSettingsPage) },
      { path: 'settings/linkedin/callback', loadComponent: () => import('./pages/linkedin-settings.page').then(m => m.LinkedInSettingsPage) },
      { path: 'settings/azure-openai', loadComponent: () => import('./pages/azure-openai-settings.page').then(m => m.AzureOpenAISettingsPage) },
      { path: 'settings/prompts', loadComponent: () => import('./pages/prompts.page').then(m => m.PromptsPage) },
      { path: 'settings/general', loadComponent: () => import('./pages/general-settings.page').then(m => m.GeneralSettingsPage) }
    ]
  },
  { path: '**', redirectTo: 'dashboard' }
];
