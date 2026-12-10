import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { SkillItem, TargetAudienceItem } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-profile-page',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">My Professional Profile</h1>
        <p class="page-subtitle">Context injected into AI content generation and job matching. Never invents unverified credentials.</p>
      </div>
      <button class="btn-primary" (click)="save()" [disabled]="saving()">
        <span class="material-icons-round">save</span> {{ saving() ? 'Saving...' : 'Save Profile' }}
      </button>
    </div>

    <form [formGroup]="form" class="grid-2">
      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">Core Identity & Positioning</h2></div>
        <div class="form-field"><label>Full Name</label><input class="form-control" formControlName="fullName" /></div>
        <div class="form-field"><label>Professional Headline</label><input class="form-control" formControlName="professionalHeadline" /></div>
        <div class="form-field"><label>Current Designation</label><input class="form-control" formControlName="currentDesignation" /></div>
        <div class="form-field"><label>Current Company (Optional)</label><input class="form-control" formControlName="currentCompany" /></div>
        <div class="grid-2" style="gap:12px;">
          <div class="form-field"><label>Years of Experience</label><input class="form-control" type="number" formControlName="yearsOfExperience" /></div>
          <div class="form-field"><label>Timezone</label><input class="form-control" formControlName="timezone" /></div>
        </div>
        <div class="form-field"><label>Professional Summary</label><textarea class="form-control" formControlName="professionalSummary"></textarea></div>
      </div>

      <div class="saas-card">
        <div class="saas-card-header"><h2 class="saas-card-title">Career Direction & Voice</h2></div>
        <div class="form-field"><label>Career Goals</label><input class="form-control" formControlName="careerGoals" /></div>
        <div class="form-field"><label>Target Job Roles (comma-separated)</label><input class="form-control" formControlName="targetJobRolesText" /></div>
        <div class="form-field"><label>Target Locations (comma-separated)</label><input class="form-control" formControlName="targetLocationsText" /></div>
        <div class="form-field"><label>Preferred Writing Tone</label><input class="form-control" formControlName="preferredWritingTone" /></div>
        <div class="form-field"><label>Content Preferences & Guardrails</label><textarea class="form-control" formControlName="contentPreferences"></textarea></div>
      </div>
    </form>

    <div class="grid-2" style="margin-top:20px;">
      <div class="saas-card">
        <div class="saas-card-header">
          <h2 class="saas-card-title">Technical Skills ({{ skills().length }})</h2>
          <div style="display:flex;gap:8px;">
            <input #skillInput class="form-control" style="width:170px;padding:6px 10px;" placeholder="Add skill (e.g. .NET 10)" />
            <button type="button" class="btn-secondary" (click)="addSkill(skillInput.value); skillInput.value=''">Add</button>
          </div>
        </div>
        <div class="chip-wrap">
          @for (s of skills(); track s.name) {
            <span class="badge badge-info">
              {{ s.name }}
              <button type="button" class="chip-x" (click)="removeSkill(s.name)">×</button>
            </span>
          }
        </div>
      </div>

      <div class="saas-card">
        <div class="saas-card-header">
          <h2 class="saas-card-title">Target Audiences ({{ audiences().length }})</h2>
          <div style="display:flex;gap:8px;">
            <input #audInput class="form-control" style="width:180px;padding:6px 10px;" placeholder="Add audience" />
            <button type="button" class="btn-secondary" (click)="addAudience(audInput.value); audInput.value=''">Add</button>
          </div>
        </div>
        <div class="chip-wrap">
          @for (a of audiences(); track a.name) {
            <span class="badge">
              {{ a.name }}
              <button type="button" class="chip-x" (click)="removeAudience(a.name)">×</button>
            </span>
          }
        </div>
      </div>
    </div>
  `,
  styles: [`
    .chip-wrap { display: flex; flex-wrap: wrap; gap: 8px; }
    .chip-x { background: none; border: none; color: inherit; cursor: pointer; font-weight: 700; margin-left: 4px; }
  `]
})
export class ProfilePage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);

  readonly saving = signal(false);
  readonly skills = signal<SkillItem[]>([]);
  readonly audiences = signal<TargetAudienceItem[]>([]);

  readonly form = this.fb.group({
    fullName: ['', Validators.required],
    professionalHeadline: ['', Validators.required],
    professionalSummary: [''],
    yearsOfExperience: [9, Validators.required],
    currentDesignation: ['', Validators.required],
    currentCompany: [''],
    careerGoals: [''],
    targetJobRolesText: [''],
    targetLocationsText: [''],
    contentPreferences: [''],
    preferredWritingTone: [''],
    timezone: ['Asia/Kolkata', Validators.required]
  });

  ngOnInit(): void {
    this.api.getProfile().subscribe(p => {
      this.form.patchValue({
        fullName: p.fullName,
        professionalHeadline: p.professionalHeadline,
        professionalSummary: p.professionalSummary,
        yearsOfExperience: p.yearsOfExperience,
        currentDesignation: p.currentDesignation,
        currentCompany: p.currentCompany,
        careerGoals: p.careerGoals,
        targetJobRolesText: p.targetJobRoles.join(', '),
        targetLocationsText: p.targetLocations.join(', '),
        contentPreferences: p.contentPreferences,
        preferredWritingTone: p.preferredWritingTone,
        timezone: p.timezone
      });
      this.skills.set(p.skills);
      this.audiences.set(p.targetAudiences);
    });
  }

  addSkill(name: string): void {
    const trimmed = name.trim();
    if (!trimmed || this.skills().some(s => s.name.toLowerCase() === trimmed.toLowerCase())) return;
    this.skills.update(list => [...list, { name: trimmed, category: 'Technical', proficiencyLevel: 'Expert', yearsUsed: 5, isPrimary: true }]);
  }

  removeSkill(name: string): void {
    this.skills.update(list => list.filter(s => s.name !== name));
  }

  addAudience(name: string): void {
    const trimmed = name.trim();
    if (!trimmed) return;
    this.audiences.update(list => [...list, { name: trimmed, description: '', priorityOrder: list.length + 1, isActive: true }]);
  }

  removeAudience(name: string): void {
    this.audiences.update(list => list.filter(a => a.name !== name));
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    this.saving.set(true);
    this.api.updateProfile({
      fullName: v.fullName!,
      professionalHeadline: v.professionalHeadline!,
      professionalSummary: v.professionalSummary ?? '',
      yearsOfExperience: Number(v.yearsOfExperience ?? 9),
      currentDesignation: v.currentDesignation!,
      currentCompany: v.currentCompany ?? '',
      careerGoals: v.careerGoals ?? '',
      targetJobRoles: (v.targetJobRolesText ?? '').split(',').map(x => x.trim()).filter(Boolean),
      targetLocations: (v.targetLocationsText ?? '').split(',').map(x => x.trim()).filter(Boolean),
      contentPreferences: v.contentPreferences ?? '',
      preferredWritingTone: v.preferredWritingTone ?? '',
      timezone: v.timezone ?? 'Asia/Kolkata',
      skills: this.skills(),
      targetAudiences: this.audiences()
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.toast.success('Professional profile updated.');
      },
      error: () => this.saving.set(false)
    });
  }
}
