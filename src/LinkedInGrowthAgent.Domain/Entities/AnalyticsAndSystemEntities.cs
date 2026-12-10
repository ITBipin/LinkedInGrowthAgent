using LinkedInGrowthAgent.Domain.Common;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Domain.Entities;

public class PostMetric : BaseEntity
{
    public Guid PublishedPostId { get; set; }
    public PublishedPost PublishedPost { get; set; } = null!;
    public DateTime SnapshotAtUtc { get; set; } = DateTime.UtcNow;
    public int Impressions { get; set; }
    public int Reactions { get; set; }
    public int Comments { get; set; }
    public int Shares { get; set; }
    public int Clicks { get; set; }
    public decimal EngagementRate { get; set; }
    public MetricSource Source { get; set; } = MetricSource.ManualEntry;

    public static decimal CalculateEngagementRate(int impressions, int reactions, int comments, int shares, int clicks = 0)
    {
        if (impressions <= 0) return 0m;
        var interactions = reactions + comments + shares + clicks;
        return Math.Round((decimal)interactions / impressions * 100m, 2);
    }
}

public class ProfileMetric : BaseEntity
{
    public Guid UserId { get; set; }
    public DateTime SnapshotDateUtc { get; set; } = DateTime.UtcNow;
    public int TotalFollowers { get; set; }
    public int NewFollowers { get; set; }
    public int ProfileViews { get; set; }
    public int SearchAppearances { get; set; }
    public int? RecruiterProfileViews { get; set; }
    public MetricSource Source { get; set; } = MetricSource.ManualEntry;
}

public class AIUsageLog : BaseEntity
{
    public Guid UserId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public string Provider { get; set; } = "AzureOpenAI";
    public string DeploymentName { get; set; } = string.Empty;
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public long DurationMs { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
}

public class AuditLog : BaseEntity
{
    public Guid? UserId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string DetailsJson { get; set; } = "{}";
    public string? IpAddress { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
}

public class LinkedInConnection : BaseEntity
{
    public Guid UserId { get; set; }
    public string LinkedInMemberId { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string? MemberEmail { get; set; }
    public string EncryptedAccessToken { get; set; } = string.Empty;
    public string? EncryptedRefreshToken { get; set; }
    public string Scopes { get; set; } = string.Empty;
    public DateTime TokenExpiresAtUtc { get; set; }
    public DateTime? RefreshTokenExpiresAtUtc { get; set; }
    public bool IsConnected { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
}

public class PromptTemplate : BaseEntity
{
    public Guid? UserId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SystemPrompt { get; set; } = string.Empty;
    public string UserPromptTemplate { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public double Temperature { get; set; } = 0.4;
    public int MaxTokens { get; set; } = 1800;
    public bool IsActive { get; set; } = true;
}

public class JobOpportunity : SoftDeletableEntity
{
    public Guid UserId { get; set; }
    public string JobTitle { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public string? JobUrl { get; set; }
    public string Location { get; set; } = string.Empty;
    public string JobDescription { get; set; } = string.Empty;
    public decimal MatchScore { get; set; }
    public string MatchedSkillsJson { get; set; } = "[]";
    public string MissingSkillsJson { get; set; } = "[]";
    public string SuggestedPostTopicsJson { get; set; } = "[]";
    public string? RecruiterOutreachDraft { get; set; }
    public JobOpportunityStatus Status { get; set; } = JobOpportunityStatus.Saved;
    public string? Notes { get; set; }
}

public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }
    public bool IsActive => !IsRevoked && DateTime.UtcNow < ExpiresAtUtc;
}

public class AppSetting : BaseEntity
{
    public Guid UserId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public bool IsSensitive { get; set; }
}
