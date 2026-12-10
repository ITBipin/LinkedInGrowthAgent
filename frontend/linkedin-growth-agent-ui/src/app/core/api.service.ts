import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import {
  AIReview,
  AnalyticsOverview,
  ApiResponse,
  ContentIdea,
  ContentPillar,
  FollowerTrendPoint,
  GrowthRecommendations,
  JobOpportunity,
  LinkedInStatus,
  MediaAsset,
  PagedResult,
  PendingApprovalItem,
  PostDetail,
  PostSummary,
  ProfessionalProfile,
  PromptTemplate,
  PublishedPost,
  PublishingJob,
  ResearchTopic,
  SettingItem,
  SettingsOverview,
  WeeklyPlanDay
} from './models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private unwrap = <T>(obs: Observable<ApiResponse<T>>): Observable<T> => obs.pipe(map(r => r.data));

  // Profile
  getProfile(): Observable<ProfessionalProfile> {
    return this.unwrap(this.http.get<ApiResponse<ProfessionalProfile>>('/api/profile'));
  }
  updateProfile(payload: Omit<ProfessionalProfile, 'id'>): Observable<ProfessionalProfile> {
    return this.unwrap(this.http.put<ApiResponse<ProfessionalProfile>>('/api/profile', payload));
  }

  // Strategy
  getPillars(): Observable<ContentPillar[]> {
    return this.unwrap(this.http.get<ApiResponse<ContentPillar[]>>('/api/strategy/pillars'));
  }
  updatePillars(pillars: Partial<ContentPillar>[]): Observable<ContentPillar[]> {
    return this.unwrap(this.http.put<ApiResponse<ContentPillar[]>>('/api/strategy/pillars', { pillars }));
  }
  getWeeklyPlan(postsPerWeek = 5): Observable<WeeklyPlanDay[]> {
    return this.unwrap(this.http.get<ApiResponse<WeeklyPlanDay[]>>(`/api/strategy/weekly-plan?postsPerWeek=${postsPerWeek}`));
  }

  // Research
  getTopics(page = 1, pageSize = 20, search = ''): Observable<PagedResult<ResearchTopic>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (search) params = params.set('search', search);
    return this.unwrap(this.http.get<ApiResponse<PagedResult<ResearchTopic>>>('/api/research/topics', { params }));
  }
  discoverTopics(focusKeyword?: string): Observable<ResearchTopic[]> {
    return this.unwrap(this.http.post<ApiResponse<ResearchTopic[]>>('/api/research/generate', { focusKeyword }));
  }
  generateIdeas(topicId: string, count = 3): Observable<ContentIdea[]> {
    return this.unwrap(this.http.post<ApiResponse<ContentIdea[]>>(`/api/research/topics/${topicId}/ideas?count=${count}`, {}));
  }
  getIdeas(page = 1, pageSize = 20): Observable<PagedResult<ContentIdea>> {
    return this.unwrap(this.http.get<ApiResponse<PagedResult<ContentIdea>>>(`/api/research/ideas?page=${page}&pageSize=${pageSize}`));
  }

  // Content
  getPosts(page = 1, pageSize = 20, status?: string, search?: string): Observable<PagedResult<PostSummary>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (status) params = params.set('status', status);
    if (search) params = params.set('search', search);
    return this.unwrap(this.http.get<ApiResponse<PagedResult<PostSummary>>>('/api/content', { params }));
  }
  getPost(id: string): Observable<PostDetail> {
    return this.unwrap(this.http.get<ApiResponse<PostDetail>>(`/api/content/${id}`));
  }
  generatePost(payload: {
    topicOrPrompt: string;
    contentPillarId?: string;
    contentIdeaId?: string;
    researchTopicId?: string;
    contentType: string;
    format: string;
    targetAudienceOverride?: string;
    autoRunReview?: boolean;
  }): Observable<PostDetail> {
    return this.unwrap(this.http.post<ApiResponse<PostDetail>>('/api/content/generate', payload));
  }
  updatePost(id: string, payload: Record<string, unknown>): Observable<PostDetail> {
    return this.unwrap(this.http.put<ApiResponse<PostDetail>>(`/api/content/${id}`, payload));
  }
  transformPost(id: string, action: string, customInstruction?: string, targetTone?: string): Observable<PostDetail> {
    return this.unwrap(this.http.post<ApiResponse<PostDetail>>(`/api/content/${id}/regenerate`, { action, customInstruction, targetTone }));
  }
  runReview(id: string, versionId?: string): Observable<AIReview> {
    const qs = versionId ? `?versionId=${versionId}` : '';
    return this.unwrap(this.http.post<ApiResponse<AIReview>>(`/api/content/${id}/review${qs}`, {}));
  }
  submitForApproval(id: string): Observable<PostDetail> {
    return this.unwrap(this.http.post<ApiResponse<PostDetail>>(`/api/content/${id}/submit-approval`, {}));
  }

  // Visuals
  getVisuals(postId?: string): Observable<MediaAsset[]> {
    const qs = postId ? `?postId=${postId}` : '';
    return this.unwrap(this.http.get<ApiResponse<MediaAsset[]>>(`/api/visuals${qs}`));
  }
  generateVisual(payload: {
    postId?: string;
    assetType: string;
    title: string;
    prompt: string;
    diagramNodes?: string[];
    preferDeterministicDiagram?: boolean;
  }): Observable<MediaAsset> {
    return this.unwrap(this.http.post<ApiResponse<MediaAsset>>('/api/visuals/generate', payload));
  }
  deleteVisual(id: string): Observable<boolean> {
    return this.unwrap(this.http.delete<ApiResponse<boolean>>(`/api/visuals/${id}`));
  }

  // Approvals
  getPendingApprovals(): Observable<PendingApprovalItem[]> {
    return this.unwrap(this.http.get<ApiResponse<PendingApprovalItem[]>>('/api/approvals'));
  }
  approvePost(postId: string, postVersionId?: string, comments?: string): Observable<unknown> {
    return this.unwrap(this.http.post<ApiResponse<unknown>>(`/api/approvals/${postId}/approve`, { postVersionId, comments }));
  }
  rejectPost(postId: string, reason: string, requestModification = false): Observable<unknown> {
    return this.unwrap(this.http.post<ApiResponse<unknown>>(`/api/approvals/${postId}/reject`, { reason, requestModification }));
  }

  // Publishing
  getPublishingQueue(): Observable<PublishingJob[]> {
    return this.unwrap(this.http.get<ApiResponse<PublishingJob[]>>('/api/publishing'));
  }
  getPublishingHistory(): Observable<PublishedPost[]> {
    return this.unwrap(this.http.get<ApiResponse<PublishedPost[]>>('/api/publishing/history'));
  }
  schedulePost(postId: string, scheduledForUtc: string, mode = 'LinkedInApi'): Observable<PublishingJob> {
    return this.unwrap(this.http.post<ApiResponse<PublishingJob>>(`/api/publishing/${postId}/schedule`, { scheduledForUtc, mode }));
  }
  publishNow(postId: string, mode = 'LinkedInApi'): Observable<PublishingJob> {
    return this.unwrap(this.http.post<ApiResponse<PublishingJob>>(`/api/publishing/${postId}/publish`, { mode }));
  }
  recordManualPublish(postId: string, externalPostUrl: string, externalLinkedInPostId?: string): Observable<PublishedPost> {
    return this.unwrap(this.http.post<ApiResponse<PublishedPost>>(`/api/publishing/${postId}/manual`, { externalPostUrl, externalLinkedInPostId }));
  }
  reconcileJob(jobId: string, didPublishSucceed: boolean, externalPostUrl?: string, notes?: string): Observable<PublishingJob> {
    return this.unwrap(this.http.post<ApiResponse<PublishingJob>>(`/api/publishing/jobs/${jobId}/reconcile`, { didPublishSucceed, externalPostUrl, notes }));
  }
  cancelJob(jobId: string): Observable<boolean> {
    return this.unwrap(this.http.post<ApiResponse<boolean>>(`/api/publishing/jobs/${jobId}/cancel`, {}));
  }

  // Analytics & Recommendations
  getAnalyticsOverview(): Observable<AnalyticsOverview> {
    return this.unwrap(this.http.get<ApiResponse<AnalyticsOverview>>('/api/analytics/overview'));
  }
  getFollowerGrowth(days = 90): Observable<FollowerTrendPoint[]> {
    return this.unwrap(this.http.get<ApiResponse<FollowerTrendPoint[]>>(`/api/analytics/followers?days=${days}`));
  }
  importAnalyticsCsv(csvContent: string): Observable<number> {
    return this.unwrap(this.http.post<ApiResponse<number>>('/api/analytics/import', { csvContent, importType: 'Profile' }));
  }
  recordProfileSnapshot(payload: Record<string, unknown>): Observable<FollowerTrendPoint> {
    return this.unwrap(this.http.post<ApiResponse<FollowerTrendPoint>>('/api/analytics/profile-snapshot', payload));
  }
  getRecommendations(): Observable<GrowthRecommendations> {
    return this.unwrap(this.http.get<ApiResponse<GrowthRecommendations>>('/api/recommendations'));
  }

  // Job Intelligence
  getJobOpportunities(): Observable<JobOpportunity[]> {
    return this.unwrap(this.http.get<ApiResponse<JobOpportunity[]>>('/api/jobs'));
  }
  createAndAnalyzeJob(payload: { jobTitle: string; companyName: string; jobUrl?: string; location: string; jobDescription: string; notes?: string }): Observable<JobOpportunity> {
    return this.unwrap(this.http.post<ApiResponse<JobOpportunity>>('/api/jobs', payload));
  }
  updateJobStatus(id: string, status: string, notes?: string): Observable<JobOpportunity> {
    return this.unwrap(this.http.put<ApiResponse<JobOpportunity>>(`/api/jobs/${id}/status`, { status, notes }));
  }
  generateJobOutreach(id: string, recruiterName?: string): Observable<JobOpportunity> {
    return this.unwrap(this.http.post<ApiResponse<JobOpportunity>>(`/api/jobs/${id}/outreach`, { recruiterName }));
  }

  // LinkedIn & Settings
  getLinkedInStatus(): Observable<LinkedInStatus> {
    return this.unwrap(this.http.get<ApiResponse<LinkedInStatus>>('/api/linkedin/status'));
  }
  getLinkedInConnectUrl(): Observable<string> {
    return this.unwrap(this.http.get<ApiResponse<string>>('/api/linkedin/connect-url'));
  }
  completeLinkedInCallback(code: string, state: string): Observable<LinkedInStatus> {
    return this.unwrap(this.http.post<ApiResponse<LinkedInStatus>>('/api/linkedin/callback', { code, state }));
  }
  disconnectLinkedIn(): Observable<boolean> {
    return this.unwrap(this.http.post<ApiResponse<boolean>>('/api/linkedin/disconnect', {}));
  }
  getSettings(): Observable<SettingsOverview> {
    return this.unwrap(this.http.get<ApiResponse<SettingsOverview>>('/api/settings'));
  }
  updateSettings(settings: SettingItem[]): Observable<SettingsOverview> {
    return this.unwrap(this.http.put<ApiResponse<SettingsOverview>>('/api/settings', { settings }));
  }
  getPromptTemplates(): Observable<PromptTemplate[]> {
    return this.unwrap(this.http.get<ApiResponse<PromptTemplate[]>>('/api/settings/prompts'));
  }
  upsertPromptTemplate(payload: Partial<PromptTemplate>): Observable<PromptTemplate> {
    return this.unwrap(this.http.put<ApiResponse<PromptTemplate>>('/api/settings/prompts', payload));
  }
  testOpenAI(): Observable<{ connected: boolean; message: string; deployment: string }> {
    return this.unwrap(this.http.post<ApiResponse<{ connected: boolean; message: string; deployment: string }>>('/api/settings/test-openai', {}));
  }
}
