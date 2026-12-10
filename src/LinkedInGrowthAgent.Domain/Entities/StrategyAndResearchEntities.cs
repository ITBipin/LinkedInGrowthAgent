using LinkedInGrowthAgent.Domain.Common;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Domain.Entities;

public class ContentPillar : BaseEntity
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal TargetPercentage { get; set; }
    public string ColorHex { get; set; } = "#0A66C2";
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ResearchTopic> ResearchTopics { get; set; } = new List<ResearchTopic>();
    public ICollection<ContentIdea> ContentIdeas { get; set; } = new List<ContentIdea>();
    public ICollection<Post> Posts { get; set; } = new List<Post>();
}

public class ResearchTopic : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid? ContentPillarId { get; set; }
    public ContentPillar? ContentPillar { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string NormalizedSourceIdentity { get; set; } = string.Empty;
    public DateTime PublishedAtUtc { get; set; }
    public decimal RelevanceScore { get; set; }
    public decimal FreshnessScore { get; set; }
    public string SuggestedPostAnglesJson { get; set; } = "[]";
    public ResearchTopicStatus Status { get; set; } = ResearchTopicStatus.Discovered;

    public ICollection<ContentIdea> ContentIdeas { get; set; } = new List<ContentIdea>();
    public ICollection<Post> Posts { get; set; } = new List<Post>();
}

public class ContentIdea : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid? ResearchTopicId { get; set; }
    public ResearchTopic? ResearchTopic { get; set; }
    public Guid? ContentPillarId { get; set; }
    public ContentPillar? ContentPillar { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Angle { get; set; } = string.Empty;
    public string TargetAudience { get; set; } = string.Empty;
    public ContentType ContentType { get; set; } = ContentType.EducationalTechnical;
    public ContentFormat Format { get; set; } = ContentFormat.MediumPost;
    public decimal PriorityScore { get; set; }
    public ContentIdeaStatus Status { get; set; } = ContentIdeaStatus.Pending;

    public ICollection<Post> Posts { get; set; } = new List<Post>();
}
