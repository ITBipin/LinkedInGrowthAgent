# Deployment Guide (Local & Azure Production)

## 1. Local Development Setup
### Prerequisites
- .NET 10 SDK (`10.0.401`)
- Node.js 22+ & npm
- SQL Server / LocalDB or Docker

### Run Locally
1. Copy `.env.example` to `.env` (or configure `appsettings.Development.json` from `appsettings.Development.example.json`).
2. Apply EF Core migrations & start the API:
   ```bash
   dotnet ef database update --project src/LinkedInGrowthAgent.Infrastructure --startup-project src/LinkedInGrowthAgent.API
   dotnet run --project src/LinkedInGrowthAgent.API --urls http://localhost:5000
   ```
3. Start the Hangfire Worker:
   ```bash
   dotnet run --project src/LinkedInGrowthAgent.Worker
   ```
4. Start the Angular 21 UI:
   ```bash
   cd frontend/linkedin-growth-agent-ui
   npm install --legacy-peer-deps
   npx ng serve --proxy-config proxy.conf.json
   ```
   Open `http://localhost:4200` and sign in with seeded credentials (`admin@linkedingrowthagent.local` / `ChangeMe!123456`).

## 2. Docker Compose Setup
```bash
docker compose up --build
```
- UI: `http://localhost:4200`
- API + Swagger: `http://localhost:5000/swagger`
- SQL Server: `localhost:1433`

## 3. Azure Production Deployment
1. Deploy infrastructure using `deployment/azure/main.bicep`:
   ```bash
   az deployment group create --resource-group rg-linkedin-growth-agent --template-file deployment/azure/main.bicep --parameters sqlAdminPassword="<STRONG_PASS>"
   ```
2. Add secrets to Azure Key Vault (`Jwt--SecretKey`, `Encryption--MasterKeyBase64`, `AzureOpenAI--ApiKey`, `LinkedIn--ClientId`, `LinkedIn--ClientSecret`, `ConnectionStrings--DefaultConnection`, `AzureBlob--ConnectionString`).
3. Configure LinkedIn Developer Portal OAuth 2.0 Redirect URI to `https://<your-ui-domain>/settings/linkedin/callback` and request `openid`, `profile`, `email`, and `w_member_social` permissions.
4. Until LinkedIn API approval is granted, use the built-in **Manual Publishing** mode in Publishing Calendar.
