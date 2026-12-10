using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Domain.Entities;

namespace LinkedInGrowthAgent.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<ProfessionalProfile> ProfessionalProfiles { get; }
    DbSet<Skill> Skills { get; }
    DbSet<ProfileSkill> ProfileSkills { get; }
    DbSet<TargetAudience> TargetAudiences { get; }
    DbSet<ContentPillar> ContentPillars { get; }
    DbSet<ResearchTopic> ResearchTopics { get; }
    DbSet<ContentIdea> ContentIdeas { get; }
    DbSet<Post> Posts { get; }
    DbSet<PostVersion> PostVersions { get; }
    DbSet<Hashtag> Hashtags { get; }
    DbSet<PostHashtag> PostHashtags { get; }
    DbSet<MediaAsset> MediaAssets { get; }
    DbSet<AIReview> AIReviews { get; }
    DbSet<Approval> Approvals { get; }
    DbSet<PublishingJob> PublishingJobs { get; }
    DbSet<PublishedPost> PublishedPosts { get; }
    DbSet<PostMetric> PostMetrics { get; }
    DbSet<ProfileMetric> ProfileMetrics { get; }
    DbSet<AIUsageLog> AIUsageLogs { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<LinkedInConnection> LinkedInConnections { get; }
    DbSet<PromptTemplate> PromptTemplates { get; }
    DbSet<JobOpportunity> JobOpportunities { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<AppSetting> AppSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
