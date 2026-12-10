import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly mode = signal<'dark' | 'light'>(this.readSaved());

  constructor() {
    this.apply(this.mode());
  }

  toggle(): void {
    const next = this.mode() === 'dark' ? 'light' : 'dark';
    this.mode.set(next);
    localStorage.setItem('lga_theme', next);
    this.apply(next);
  }

  private apply(mode: 'dark' | 'light'): void {
    document.body.classList.remove('theme-dark', 'theme-light');
    document.body.classList.add(mode === 'dark' ? 'theme-dark' : 'theme-light');
  }

  private readSaved(): 'dark' | 'light' {
    const saved = localStorage.getItem('lga_theme');
    return saved === 'light' ? 'light' : 'dark';
  }
}
