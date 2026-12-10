using LinkedInGrowthAgent.Domain.Common;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Domain.Entities;

public class MediaAsset : SoftDeletableEntity
{
    public Guid UserId { get; set; }
    public Guid? PostId { get; set; }
    public Post? Post { get; set; }
    public MediaAssetType AssetType { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "image/png";
    public long SizeBytes { get; set; }
    public string BlobPath { get; set; } = string.Empty;
    public string PublicUrl { get; set; } = string.Empty;
    public string PromptUsed { get; set; } = string.Empty;
    public string? SvgSource { get; set; }
    public string MetadataJson { get; set; } = "{}";
}

public class AIReview : BaseEntity
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid PostVersionId { get; set; }
    public PostVersion PostVersion { get; set; } = null!;

    public decimal OverallScore { get; set; }
    public decimal TechnicalAccuracyScore { get; set; }
    public decimal AudienceRelevanceScore { get; set; }
    public decimal ReadabilityScore { get; set; }
    public decimal OriginalityScore { get; set; }
    public decimal ProfessionalToneScore { get; set; }
    public decimal CareerAlignmentScore { get; set; }

    public decimal ThresholdUsed { get; set; } = 80m;
    public bool PassedThreshold { get; set; }
    public bool RequiresHumanVerification { get; set; }
    public SourceVerificationStatus SourceVerificationStatus { get; set; } = SourceVerificationStatus.Unverified;
    public bool RepetitionDetected { get; set; }

    public string ImprovementSuggestionsJson { get; set; } = "[]";
    public string PotentialFactualErrorsJson { get; set; } = "[]";
    public string UnsupportedClaimsJson { get; set; } = "[]";
    public string RawModelResponseJson { get; set; } = "{}";
    public DateTime ReviewedAtUtc { get; set; } = DateTime.UtcNow;
}

public class Approval : BaseEntity
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid PostVersionId { get; set; }
    public PostVersion PostVersion { get; set; } = null!;
    public string ApprovedContentHash { get; set; } = string.Empty;
    public ApprovalAction Action { get; set; }
    public Guid DecisionByUserId { get; set; }
    public string? Comments { get; set; }
    public bool IsActive { get; set; }
    public DateTime? InvalidatedAtUtc { get; set; }
    public string? InvalidationReason { get; set; }
}

public class PublishingJob : BaseEntity
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid PostVersionId { get; set; }
    public Guid ApprovalId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public PublishMode PublishMode { get; set; } = PublishMode.LinkedInApi;
    public DateTime ScheduledForUtc { get; set; }
    public PublishingJobStatus Status { get; set; } = PublishingJobStatus.Queued;
    public string? HangfireJobId { get; set; }
    public int AttemptCount { get; set; }
    public string? LastError { get; set; }
    public string? ExternalRequestPayloadHash { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

public class PublishedPost : BaseEntity
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid PostVersionId { get; set; }
    public Guid? PublishingJobId { get; set; }
    public string? ExternalLinkedInPostId { get; set; }
    public string? ExternalPostUrl { get; set; }
    public PublishMode PublishMode { get; set; }
    public DateTime PublishedAtUtc { get; set; } = DateTime.UtcNow;
    public bool ConfirmedByUser { get; set; }

    public ICollection<PostMetric> PostMetrics { get; set; } = new List<PostMetric>();
}
