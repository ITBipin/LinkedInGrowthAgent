import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { JobOpportunity } from '../core/models';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-jobs-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Recruiter & Career Intelligence</h1>
        <p class="page-subtitle">Match target job descriptions against your verified skills and prepare manual outreach drafts (never auto-sent).</p>
      </div>
    </div>

    <div class="saas-card" style="margin-bottom:20px;">
      <div class="saas-card-header"><h2 class="saas-card-title">Analyze New Target Role</h2></div>
      <div class="grid-2" style="gap:12px;">
        <div>
          <div class="form-field"><label>Job Title</label><input class="form-control" [(ngModel)]="jobTitle" placeholder="Senior .NET Architect / AI Solution Architect" /></div>
          <div class="form-field"><label>Company Name</label><input class="form-control" [(ngModel)]="companyName" /></div>
          <div class="form-field"><label>Location</label><input class="form-control" [(ngModel)]="location" placeholder="India / USA / UK / Remote" /></div>
          <div class="form-field"><label>Job Posting URL (Optional)</label><input class="form-control" [(ngModel)]="jobUrl" /></div>
        </div>
        <div>
          <div class="form-field"><label>Job Description</label><textarea class="form-control" style="min-height:190px;" [(ngModel)]="jobDescription" placeholder="Paste job description to match against your skills..."></textarea></div>
          <button class="btn-primary" [disabled]="analyzing()" (click)="analyze()">
            {{ analyzing() ? 'Analyzing Skill Match...' : 'Analyze Match & Generate Topics' }}
          </button>
        </div>
      </div>
    </div>

    <div class="grid-2">
      @for (j of jobs(); track j.id) {
        <div class="saas-card">
          <div class="saas-card-header">
            <div>
              <h3 style="margin:0;">{{ j.jobTitle }} — {{ j.companyName }}</h3>
              <div style="font-size:0.78rem;color:var(--text-muted)">{{ j.location }} • {{ j.status }}</div>
            </div>
            <span class="badge badge-success">Match {{ j.matchScore }}%</span>
          </div>
          <div style="margin-bottom:8px;">
            <strong>Matched Skills:</strong> {{ j.matchedSkills.join(', ') }}
          </div>
          @if (j.missingSkills.length) {
            <div style="margin-bottom:8px;color:var(--accent-warning);font-size:0.85rem;">
              <strong>Gaps to Address:</strong> {{ j.missingSkills.join(', ') }}
            </div>
          }
          @if (j.recruiterOutreachDraft) {
            <div style="background:var(--bg-canvas);padding:10px;border-radius:8px;font-size:0.84rem;margin-top:8px;">
              <strong>Manual Outreach Draft (copy & review before sending):</strong>
              <p style="margin:6px 0 0;">{{ j.recruiterOutreachDraft }}</p>
            </div>
          }
        </div>
      } @empty {
        <div class="saas-card empty-state">No job opportunities tracked yet.</div>
      }
    </div>
  `
})
export class JobsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly jobs = signal<JobOpportunity[]>([]);
  readonly analyzing = signal(false);

  jobTitle = '';
  companyName = '';
  location = 'India / Remote';
  jobUrl = '';
  jobDescription = '';

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.api.getJobOpportunities().subscribe(list => this.jobs.set(list));
  }

  analyze(): void {
    if (!this.jobTitle.trim() || !this.companyName.trim() || !this.jobDescription.trim()) return;
    this.analyzing.set(true);
    this.api.createAndAnalyzeJob({
      jobTitle: this.jobTitle,
      companyName: this.companyName,
      location: this.location,
      jobUrl: this.jobUrl || undefined,
      jobDescription: this.jobDescription
    }).subscribe({
      next: () => {
        this.analyzing.set(false);
        this.toast.success('Job analyzed against your profile.');
        this.jobTitle = '';
        this.companyName = '';
        this.jobDescription = '';
        this.load();
      },
      error: () => this.analyzing.set(false)
    });
  }
}
