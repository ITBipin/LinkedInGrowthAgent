# LinkedIn AI Growth Agent

Production-ready full-stack AI-powered personal branding and LinkedIn growth management platform built with **.NET 10**, **EF Core 10**, **SQL Server**, **Hangfire**, **Azure OpenAI**, and **Angular 21**.

> **Core Principle:** AI assists with research, drafting, diagramming, and quality evaluation — **explicit human approval (bound to a SHA-256 content hash) is mandatory before any post can be scheduled or published.** Automated likes, comments, connection requests, DMs, and scraping are strictly prohibited.

## Architecture & Projects
- `src/LinkedInGrowthAgent.Domain` — Domain entities, enums, SHA-256 content hash invariants, `Post` approval/publishing state machine, content strategy validators.
- `src/LinkedInGrowthAgent.Application` — CQRS commands & queries (MediatR), FluentValidation behaviors, service abstractions across 14 modules.
- `src/LinkedInGrowthAgent.Infrastructure` — EF Core 10 (`ApplicationDbContext` + separate `IEntityTypeConfiguration`s + migrations + seeder), ASP.NET Core Identity + JWT refresh token rotation, AES-256-GCM OAuth token encryption, Azure OpenAI client (with local deterministic fallback), deterministic SVG architecture diagram engine, official LinkedIn OAuth 2.0 / Posts API adapter, RSS research aggregator, Azure Blob Storage (with local disk fallback), Hangfire background jobs.
- `src/LinkedInGrowthAgent.API` — REST API, Swagger/OpenAPI, Correlation ID & global exception middleware, rate limiting, health checks, Hangfire dashboard.
- `src/LinkedInGrowthAgent.Worker` — Dedicated Hangfire worker host running configurable recurring jobs (`Asia/Kolkata` timezone by default).
- `frontend/linkedin-growth-agent-ui` — Angular 21 standalone SaaS dashboard (19 lazy-loaded routes, dark/light theme, signals, reactive forms, Chart.js, LinkedIn feed preview, manual publishing workflow).
- `tests/LinkedInGrowthAgent.UnitTests` & `tests/LinkedInGrowthAgent.IntegrationTests` — xUnit + FluentAssertions + NSubstitute + `WebApplicationFactory<Program>`.

## Quick Start
1. **Backend API**:
   ```bash
   dotnet run --project src/LinkedInGrowthAgent.API --urls http://localhost:5000
   ```
2. **Background Worker**:
   ```bash
   dotnet run --project src/LinkedInGrowthAgent.Worker
   ```
3. **Angular 21 Dashboard**:
   ```bash
   cd frontend/linkedin-growth-agent-ui
   npx ng serve --proxy-config proxy.conf.json
   ```
4. **Tests**:
   ```bash
   dotnet test LinkedInGrowthAgent.sln
   cd frontend/linkedin-growth-agent-ui && npm test -- --watch=false
   ```

## Documentation
- [Architecture Overview](docs/architecture/ARCHITECTURE.md)
- [Database Schema](docs/database/DATABASE.md)
- [REST API Reference](docs/api/API.md)
- [Deployment Guide](docs/deployment/DEPLOYMENT.md)
