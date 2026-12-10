import { Injectable, signal, computed } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { Observable, tap, map } from 'rxjs';
import { ApiResponse, AuthTokensResult } from './models';

const STORAGE_KEY = 'lga_auth_session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly sessionSignal = signal<AuthTokensResult | null>(this.loadStoredSession());

  readonly session = this.sessionSignal.asReadonly();
  readonly isAuthenticated = computed(() => {
    const s = this.sessionSignal();
    return !!s?.accessToken;
  });
  readonly currentUserName = computed(() => this.sessionSignal()?.fullName ?? 'Creator');
  readonly currentUserEmail = computed(() => this.sessionSignal()?.email ?? '');

  constructor(private readonly http: HttpClient, private readonly router: Router) {}

  login(email: string, password: string): Observable<AuthTokensResult> {
    return this.http.post<ApiResponse<AuthTokensResult>>('/api/auth/login', { email, password }).pipe(
      map(res => res.data),
      tap(tokens => this.setSession(tokens))
    );
  }

  register(email: string, password: string, fullName: string): Observable<AuthTokensResult> {
    return this.http.post<ApiResponse<AuthTokensResult>>('/api/auth/register', { email, password, fullName }).pipe(
      map(res => res.data),
      tap(tokens => this.setSession(tokens))
    );
  }

  refreshToken(): Observable<AuthTokensResult> {
    const current = this.sessionSignal();
    return this.http.post<ApiResponse<AuthTokensResult>>('/api/auth/refresh', {
      refreshToken: current?.refreshToken ?? ''
    }).pipe(
      map(res => res.data),
      tap(tokens => this.setSession(tokens))
    );
  }

  logout(): void {
    const refreshToken = this.sessionSignal()?.refreshToken;
    if (this.sessionSignal()?.accessToken) {
      this.http.post('/api/auth/logout', { refreshToken }).subscribe({ error: () => {} });
    }
    this.clearSession();
    this.router.navigate(['/login']);
  }

  getAccessToken(): string | null {
    return this.sessionSignal()?.accessToken ?? null;
  }

  private setSession(tokens: AuthTokensResult): void {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(tokens));
    this.sessionSignal.set(tokens);
  }

  clearSession(): void {
    localStorage.removeItem(STORAGE_KEY);
    this.sessionSignal.set(null);
  }

  private loadStoredSession(): AuthTokensResult | null {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      return raw ? JSON.parse(raw) as AuthTokensResult : null;
    } catch {
      return null;
    }
  }
}
