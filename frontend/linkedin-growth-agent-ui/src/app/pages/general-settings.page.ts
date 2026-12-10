import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { SettingItem } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-general-settings-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">General Settings</h1>
        <p class="page-subtitle">Configure AI quality scoring thresholds, timezone, and publishing defaults.</p>
      </div>
      <button class="btn-primary" (click)="save()">Save Settings</button>
    </div>

    <div class="saas-card">
      @for (s of settings(); track s.key) {
        <div class="form-field">
          <label>{{ s.key }} <span class="badge">{{ s.category }}</span></label>
          <input class="form-control" [(ngModel)]="s.value" />
        </div>
      }
    </div>
  `
})
export class GeneralSettingsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly settings = signal<SettingItem[]>([]);

  ngOnInit(): void {
    this.api.getSettings().subscribe(ov => this.settings.set(ov.settings));
  }

  save(): void {
    this.api.updateSettings(this.settings()).subscribe(ov => {
      this.settings.set(ov.settings);
      this.toast.success('Settings saved.');
    });
  }
}
