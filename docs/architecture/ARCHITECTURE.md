# Architecture Overview — LinkedIn AI Growth Agent

## 1. Modular Monolith & Clean Architecture

```
Angular 21 SPA (linkedin-growth-agent-ui)
        │  HTTPS / JWT Bearer + Refresh Token Rotation
        ▼
LinkedInGrowthAgent.API (.NET 10)  ◄──►  LinkedInGrowthAgent.Worker (Hangfire)
        │                                        │
        └──────────► LinkedInGrowthAgent.Application (MediatR CQRS + FluentValidation)
                             │
                             ▼
                     LinkedInGrowthAgent.Domain (Entities, State Machine, SHA-256 Hash Invariants)
                             ▲
                     LinkedInGrowthAgent.Infrastructure (EF Core 10, SQL Server, Identity, Azure OpenAI, LinkedIn API, Blob Storage)
```

## 2. Dependency Rules
- **Domain**: Zero external dependencies. Holds all 25 core domain entities, enums, `ContentHashHelper`, `ContentStrategyValidator`, and `Post` approval/publishing state machine invariants.
- **Application**: Depends only on `Domain`, `MediatR`, `FluentValidation`, and `EF Core` abstractions (`IApplicationDbContext`).
- **Infrastructure**: Implements `IApplicationDbContext`, ASP.NET Core Identity, AES-256-GCM OAuth token encryption, Azure OpenAI structured JSON client (+ local fallback), deterministic SVG architecture diagram engine, official LinkedIn OAuth 2.0 / Posts API adapter, RSS feed client, Azure Blob Storage (+ local fallback), and Hangfire recurring/scheduled jobs.
- **API & Worker**: Thin composition hosts with Serilog, Application Insights, Correlation IDs, Rate Limiting, CORS, Swagger, Health Checks, and Key Vault integration.

## 3. Human-in-the-Loop Safety Invariants
1. `Post.Approve(version, userId, comments)` binds the `Approval` record to `PostVersion.Id` and `PostVersion.ContentHash` (SHA-256).
2. Any call to `Post.AddVersion(...)` when `Status` is `Approved` or `Scheduled` automatically invalidates active approvals (`IsActive = false`), clears `ApprovedVersionId`, and reverts `Status` to `Draft`.
3. `PublishingExecutor` verifies `post.HasValidActiveApproval()` immediately before dispatching to LinkedIn.
4. Network timeouts or HTTP 429/5xx errors move both `PublishingJob` and `Post` to `OutcomeUnknown`, blocking duplicate retries until human reconciliation.
5. Zero automation for likes, comments, connection requests, DMs, or scraping.
