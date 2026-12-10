namespace LinkedInGrowthAgent.Infrastructure.Options;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "LinkedInGrowthAgent.API";
    public string Audience { get; set; } = "LinkedInGrowthAgent.UI";
    public int AccessTokenMinutes { get; set; } = 30;
    public int RefreshTokenDays { get; set; } = 7;
}

public class EncryptionOptions
{
    public const string SectionName = "Encryption";
    public string MasterKeyBase64 { get; set; } = string.Empty;
}

public class AzureOpenAIOptions
{
    public const string SectionName = "AzureOpenAI";
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string DeploymentName { get; set; } = "gpt-4o";
    public string ImageDeploymentName { get; set; } = "dall-e-3";
    public string ApiVersion { get; set; } = "2024-10-21";
    public bool UseMockWhenUnconfigured { get; set; } = true;
}

public class LinkedInOptions
{
    public const string SectionName = "LinkedIn";
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = "http://localhost:4200/settings/linkedin/callback";
    public string Scopes { get; set; } = "openid profile email w_member_social";
    public string ApiBaseUrl { get; set; } = "https://api.linkedin.com";
}

public class AzureBlobOptions
{
    public const string SectionName = "AzureBlob";
    public string ConnectionString { get; set; } = string.Empty;
    public string ContainerName { get; set; } = "linkedin-growth-assets";
    public string LocalFallbackPath { get; set; } = "local-blobs";
}

public class SchedulerOptions
{
    public const string SectionName = "Scheduler";
    public string DefaultTimezone { get; set; } = "Asia/Kolkata";
    public bool EnableRecurringJobs { get; set; } = true;
    public string TopicDiscoveryCron { get; set; } = "0 7 * * *";
    public string IdeaGenerationCron { get; set; } = "30 7 * * *";
    public string DraftGenerationCron { get; set; } = "0 8 * * *";
    public string PublishingQueueCron { get; set; } = "*/5 * * * *";
    public string AnalyticsSyncCron { get; set; } = "0 22 * * *";
    public string WeeklyReportCron { get; set; } = "0 18 * * 0";
}

public class SeedAdminOptions
{
    public const string SectionName = "SeedAdmin";
    public string Email { get; set; } = "admin@linkedingrowthagent.local";
    public string Password { get; set; } = "ChangeMe!123456";
    public string FullName { get; set; } = "Bipin Kumar";
}
