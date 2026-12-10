# Database Schema & Constraints

Engine: **Microsoft SQL Server** via **EF Core 10 Code First** (`IEntityTypeConfiguration` per entity).

## Core Tables (25+ Entities)
- **Identity & Auth**: `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `RoleClaims`, `UserTokens`, `RefreshTokens`
- **Profile & Strategy**: `ProfessionalProfiles`, `Skills`, `ProfileSkills`, `TargetAudiences`, `ContentPillars`
- **Research & Content**: `ResearchTopics`, `ContentIdeas`, `Posts`, `PostVersions`, `Hashtags`, `PostHashtags`, `MediaAssets`
- **Review, Approval & Publishing**: `AIReviews`, `Approvals`, `PublishingJobs`, `PublishedPosts`
- **Analytics & Career**: `PostMetrics`, `ProfileMetrics`, `JobOpportunities`
- **Observability & System**: `AIUsageLogs`, `AuditLogs`, `LinkedInConnections`, `PromptTemplates`, `AppSettings`

## Critical Relational Constraints
- `PostVersions`: Unique index `(PostId, VersionNumber)`
- `Approvals`: Unique index `(PostVersionId, Action)`
- `PublishingJobs`: Unique index `(IdempotencyKey)`
- `PublishedPosts`: Filtered unique index `(ExternalLinkedInPostId)` where not null
- `ResearchTopics`: Unique index `(NormalizedSourceIdentity)` preventing duplicate topic ingestion
- `Skills` & `Hashtags`: Unique normalized names/tags
- `ProfessionalProfiles` & `LinkedInConnections`: Unique `(UserId)`
- Soft delete query filters on `ProfessionalProfiles`, `Posts`, `MediaAssets`, `JobOpportunities`.
- All timestamps persisted in **UTC**.
