import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { ContentPillar, WeeklyPlanDay } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-strategy-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Content Strategy & Pillars</h1>
        <p class="page-subtitle">Configure your technical branding distribution. Active pillars must equal exactly 100%.</p>
      </div>
      <div style="display:flex;gap:10px;align-items:center;">
        <span class="badge" [class.badge-success]="totalPercentage() === 100" [class.badge-danger]="totalPercentage() !== 100">
          Total: {{ totalPercentage() }}%
        </span>
        <button class="btn-secondary" (click)="addPillar()">+ Add Pillar</button>
        <button class="btn-primary" [disabled]="totalPercentage() !== 100 || saving()" (click)="save()">
          {{ saving() ? 'Saving...' : 'Save Strategy' }}
        </button>
      </div>
    </div>

    <div class="grid-2">
      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">Configured Content Pillars</h2></div>
        @for (p of pillars(); track p.id || $index) {
          <div class="pillar-row">
            <div style="display:flex;gap:10px;align-items:center;margin-bottom:8px;">
              <input type="color" [(ngModel)]="p.colorHex" style="width:32px;height:32px;border:none;background:none;cursor:pointer;" />
              <input class="form-control" [(ngModel)]="p.name" placeholder="Pillar name" />
              <input class="form-control" type="number" [(ngModel)]="p.targetPercentage" (ngModelChange)="recalc()" style="width:90px;" />
              <span>%</span>
              <label style="display:flex;align-items:center;gap:4px;font-size:0.8rem;">
                <input type="checkbox" [(ngModel)]="p.isActive" (ngModelChange)="recalc()" /> Active
              </label>
            </div>
            <input class="form-control" [(ngModel)]="p.description" placeholder="Description" />
          </div>
        }
      </div>

      <div class="saas-card">
        <div class="saas-card-header">
          <h2 class="saas-card-title">Weekly Content Plan</h2>
          <button class="btn-secondary" (click)="loadPlan()">Regenerate Plan</button>
        </div>
        @for (day of weeklyPlan(); track day.dayOfWeek) {
          <div class="plan-day">
            <span class="dot" [style.background]="day.colorHex"></span>
            <div style="flex:1;">
              <div style="font-weight:600;font-size:0.9rem;">{{ day.dayOfWeek }} — {{ day.pillarName }}</div>
              <div style="font-size:0.78rem;color:var(--text-secondary)">{{ day.recommendedFormat }} • {{ day.suggestedFocus }}</div>
            </div>
          </div>
        }
      </div>
    </div>
  `,
  styles: [`
    .pillar-row { padding: 12px; border: 1px solid var(--border-subtle); border-radius: 10px; margin-bottom: 12px; }
    .plan-day { display: flex; align-items: center; gap: 12px; padding: 10px 0; border-bottom: 1px solid var(--border-subtle); }
    .dot { width: 12px; height: 12px; border-radius: 50%; flex-shrink: 0; }
  `]
})
export class StrategyPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly pillars = signal<ContentPillar[]>([]);
  readonly weeklyPlan = signal<WeeklyPlanDay[]>([]);
  readonly saving = signal(false);
  readonly totalPercentage = signal(0);

  ngOnInit(): void {
    this.api.getPillars().subscribe(list => {
      this.pillars.set(list);
      this.recalc();
    });
    this.loadPlan();
  }

  recalc(): void {
    const sum = this.pillars()
      .filter(p => p.isActive)
      .reduce((acc, p) => acc + Number(p.targetPercentage || 0), 0);
    this.totalPercentage.set(Math.round(sum * 100) / 100);
  }

  addPillar(): void {
    this.pillars.update(list => [...list, {
      id: '', name: 'New Pillar', slug: '', description: '', targetPercentage: 0,
      colorHex: '#38bdf8', displayOrder: list.length + 1, isActive: true
    }]);
    this.recalc();
  }

  save(): void {
    this.saving.set(true);
    const payload = this.pillars().map((p, i) => ({
      ...p,
      id: p.id || undefined,
      displayOrder: i + 1
    }));
    this.api.updatePillars(payload).subscribe({
      next: res => {
        this.pillars.set(res);
        this.recalc();
        this.saving.set(false);
        this.toast.success('Content strategy saved.');
        this.loadPlan();
      },
      error: () => this.saving.set(false)
    });
  }

  loadPlan(): void {
    this.api.getWeeklyPlan(5).subscribe(plan => this.weeklyPlan.set(plan));
  }
}
