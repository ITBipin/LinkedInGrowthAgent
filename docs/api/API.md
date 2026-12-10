# REST API Reference

All responses use the envelope:
```json
{
  "success": true,
  "message": "Success",
  "data": {},
  "errors": [],
  "correlationId": "..."
}
```

## Endpoints
- **Auth**: `POST /api/auth/register`, `/api/auth/login`, `/api/auth/refresh`, `/api/auth/logout`
- **Profile & Strategy**: `GET/PUT /api/profile`, `GET/PUT /api/strategy/pillars`, `GET /api/strategy/weekly-plan`
- **Research**: `GET /api/research/topics`, `GET /api/research/topics/{id}`, `POST /api/research/generate`, `POST /api/research/topics/{id}/ideas`, `GET /api/research/ideas`
- **Content**: `GET /api/content`, `GET /api/content/{id}`, `POST /api/content/generate`, `PUT /api/content/{id}`, `POST /api/content/{id}/regenerate`, `POST /api/content/{id}/review`, `GET /api/content/{id}/reviews`, `POST /api/content/{id}/submit-approval`, `GET /api/content/{id}/compare`
- **Visuals**: `GET /api/visuals`, `POST /api/visuals/generate`, `POST /api/visuals/upload`, `DELETE /api/visuals/{id}`
- **Approvals**: `GET /api/approvals`, `POST /api/approvals/{id}/approve`, `POST /api/approvals/{id}/reject`
- **Publishing**: `GET /api/publishing`, `GET /api/publishing/history`, `POST /api/publishing/{id}/publish`, `POST /api/publishing/{id}/schedule`, `POST /api/publishing/{id}/manual`, `POST /api/publishing/jobs/{jobId}/reconcile`, `POST /api/publishing/jobs/{jobId}/cancel`
- **Analytics & Growth**: `GET /api/analytics/overview`, `GET /api/analytics/posts`, `GET /api/analytics/followers`, `POST /api/analytics/import`, `POST /api/analytics/profile-snapshot`, `POST /api/analytics/post-snapshot`, `GET /api/recommendations`
- **Job Intelligence**: `GET/POST /api/jobs`, `PUT /api/jobs/{id}/status`, `POST /api/jobs/{id}/outreach`
- **LinkedIn & Settings**: `GET /api/linkedin/status`, `GET /api/linkedin/connect-url`, `POST /api/linkedin/callback`, `POST /api/linkedin/disconnect`, `GET/PUT /api/settings`, `GET/PUT /api/settings/prompts`, `POST /api/settings/test-openai`
- **Health & Hangfire**: `GET /health`, `/hangfire`
