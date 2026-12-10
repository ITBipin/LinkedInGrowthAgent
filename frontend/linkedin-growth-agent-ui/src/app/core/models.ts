export interface ApiResponse<T> {
  success: boolean;
  message: string;
  data: T;
  errors: string[];
  correlationId?: string;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface AuthTokensResult {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  userId: string;
  email: string;
  fullName: string;
  roles: string[];
}

export interface SkillItem {
  name: string;
  category: string;
  proficiencyLevel: string;
  yearsUsed: number;
  isPrimary: boolean;
}

export interface TargetAudienceItem {
  id?: string;
  name: string;
  description: string;
  priorityOrder: number;
  isActive: boolean;
}

export interface ProfessionalProfile {
  id: string;
  fullName: string;
  professionalHeadline: string;
  professionalSummary: string;
  yearsOfExperience: number;
  currentDesignation: string;
  currentCompany: string;
  careerGoals: string;
  targetJobRoles: string[];
  targetLocations: string[];
  contentPreferences: string;
  preferredWritingTone: string;
  timezone: string;
  skills: SkillItem[];
  targetAudiences: TargetAudienceItem[];
}

export interface ContentPillar {
  id: string;
  name: string;
  slug: string;
  description: string;
  targetPercentage: number;
  colorHex: string;
  displayOrder: number;
  isActive: boolean;
}

export interface WeeklyPlanDay {
  dayOfWeek: string;
  dateUtc: string;
  pillarId: string;
  pillarName: string;
  colorHex: string;
  recommendedFormat: string;
  suggestedFocus: string;
}

export interface ResearchTopic {
  id: string;
  contentPillarId?: string;
  contentPillarName?: string;
  title: string;
  summary: string;
  sourceName: string;
  sourceUrl: string;
  publishedAtUtc: string;
  relevanceScore: number;
  freshnessScore: number;
  suggestedPostAngles: string[];
  status: string;
  createdAtUtc: string;
}

export interface ContentIdea {
  id: string;
  researchTopicId?: string;
  contentPillarId?: string;
  contentPillarName?: string;
  title: string;
  angle: string;
  targetAudience: string;
  contentType: string;
  format: string;
  priorityScore: number;
  status: string;
  createdAtUtc: string;
}

export interface PostVersion {
  id: string;
  versionNumber: number;
  title: string;
  openingHook: string;
  mainContent: string;
  practicalExample: string;
  callToAction: string;
  suggestedVisual?: string;
  sourceUrls: string[];
  targetAudience: string;
  contentHash: string;
  changeSummary: string;
  formattedLinkedInPreview: string;
  createdAtUtc: string;
}

export interface AIReview {
  id: string;
  postId: string;
  postVersionId: string;
  overallScore: number;
  technicalAccuracyScore: number;
  audienceRelevanceScore: number;
  readabilityScore: number;
  originalityScore: number;
  professionalToneScore: number;
  careerAlignmentScore: number;
  thresholdUsed: number;
  passedThreshold: boolean;
  requiresHumanVerification: boolean;
  sourceVerificationStatus: string;
  repetitionDetected: boolean;
  improvementSuggestions: string[];
  potentialFactualErrors: string[];
  unsupportedClaims: string[];
  reviewedAtUtc: string;
}

export interface MediaAsset {
  id: string;
  postId?: string;
  assetType: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  publicUrl: string;
  promptUsed: string;
  svgSource?: string;
  createdAtUtc: string;
}

export interface PostSummary {
  id: string;
  contentPillarId?: string;
  contentPillarName?: string;
  contentType: string;
  format: string;
  status: string;
  currentVersionNumber: number;
  approvedVersionId?: string;
  scheduledForUtc?: string;
  latestTitle: string;
  latestHook: string;
  latestReviewScore?: number;
  passedReviewThreshold?: boolean;
  hashtags: string[];
  updatedAtUtc: string;
}

export interface PostDetail {
  id: string;
  contentPillarId?: string;
  contentPillarName?: string;
  contentIdeaId?: string;
  researchTopicId?: string;
  contentType: string;
  format: string;
  status: string;
  currentVersionNumber: number;
  approvedVersionId?: string;
  hasValidActiveApproval: boolean;
  scheduledForUtc?: string;
  hashtags: string[];
  currentVersion?: PostVersion;
  versions: PostVersion[];
  reviews: AIReview[];
  mediaAssets: MediaAsset[];
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface PendingApprovalItem {
  postId: string;
  postVersionId: string;
  versionNumber: number;
  title: string;
  openingHook: string;
  mainContent: string;
  practicalExample: string;
  callToAction: string;
  contentHash: string;
  status: string;
  latestReviewScore?: number;
  passedThreshold?: boolean;
  requiresHumanVerification: boolean;
  hashtags: string[];
  updatedAtUtc: string;
}

export interface PublishingJob {
  id: string;
  postId: string;
  postTitle: string;
  postVersionId: string;
  idempotencyKey: string;
  publishMode: string;
  scheduledForUtc: string;
  status: string;
  hangfireJobId?: string;
  attemptCount: number;
  lastError?: string;
  startedAtUtc?: string;
  completedAtUtc?: string;
}

export interface PublishedPost {
  id: string;
  postId: string;
  postTitle: string;
  postVersionId: string;
  externalLinkedInPostId?: string;
  externalPostUrl?: string;
  publishMode: string;
  publishedAtUtc: string;
  confirmedByUser: boolean;
}

export interface AnalyticsOverview {
  totalFollowers: number;
  newFollowersLast30Days: number;
  profileViewsLast30Days: number;
  searchAppearancesLast30Days: number;
  totalPublishedPosts: number;
  totalImpressions: number;
  totalReactions: number;
  totalComments: number;
  totalShares: number;
  averageEngagementRate: number;
  pendingApprovalsCount: number;
  draftsCount: number;
  scheduledCount: number;
  categoryPerformance: { categoryName: string; publishedCount: number; totalImpressions: number; averageEngagementRate: number }[];
  topPosts: { publishedPostId: string; postId: string; title: string; pillarName: string; publishedAtUtc: string; impressions: number; reactions: number; comments: number; shares: number; engagementRate: number }[];
  publishingFrequency: { weekLabel: string; postsCount: number }[];
  hasRealMetrics: boolean;
}

export interface FollowerTrendPoint {
  snapshotDateUtc: string;
  totalFollowers: number;
  newFollowers: number;
  profileViews: number;
  searchAppearances: number;
  recruiterProfileViews?: number;
}

export interface GrowthRecommendations {
  topPerformingTopics: string[];
  bestFormats: string[];
  underrepresentedPillars: string[];
  repetitiveTopicWarnings: string[];
  nextContentSuggestions: string[];
  strategicSummary: string;
  disclaimerNote: string;
  generatedAtUtc: string;
}

export interface JobOpportunity {
  id: string;
  jobTitle: string;
  companyName: string;
  jobUrl?: string;
  location: string;
  jobDescription: string;
  matchScore: number;
  matchedSkills: string[];
  missingSkills: string[];
  suggestedPostTopics: string[];
  recruiterOutreachDraft?: string;
  status: string;
  notes?: string;
  createdAtUtc: string;
}

export interface LinkedInStatus {
  isApiConfigured: boolean;
  isConnected: boolean;
  memberId?: string;
  memberName?: string;
  memberEmail?: string;
  scopes?: string;
  tokenExpiresAtUtc?: string;
  manualFallbackAvailable: boolean;
}

export interface PromptTemplate {
  id: string;
  key: string;
  name: string;
  category: string;
  systemPrompt: string;
  userPromptTemplate: string;
  version: number;
  temperature: number;
  maxTokens: number;
  isActive: boolean;
}

export interface SettingItem {
  key: string;
  value: string;
  category: string;
  isSensitive: boolean;
}

export interface SettingsOverview {
  settings: SettingItem[];
  azureOpenAIConfigured: boolean;
  activeDeploymentName: string;
  linkedInConfigured: boolean;
}
