using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using LinkedInGrowthAgent.Domain.Entities;

namespace LinkedInGrowthAgent.Infrastructure.Persistence.Configurations;

public class PostMetricConfiguration : IEntityTypeConfiguration<PostMetric>
{
    public void Configure(EntityTypeBuilder<PostMetric> builder)
    {
        builder.ToTable("PostMetrics");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EngagementRate).HasPrecision(6, 2);
        builder.HasIndex(x => new { x.PublishedPostId, x.SnapshotAtUtc });

        builder.HasOne(x => x.PublishedPost)
            .WithMany(p => p.PostMetrics)
            .HasForeignKey(x => x.PublishedPostId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProfileMetricConfiguration : IEntityTypeConfiguration<ProfileMetric>
{
    public void Configure(EntityTypeBuilder<ProfileMetric> builder)
    {
        builder.ToTable("ProfileMetrics");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.UserId, x.SnapshotDateUtc });
    }
}

public class AIUsageLogConfiguration : IEntityTypeConfiguration<AIUsageLog>
{
    public void Configure(EntityTypeBuilder<AIUsageLog> builder)
    {
        builder.ToTable("AIUsageLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OperationType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Provider).HasMaxLength(60).IsRequired();
        builder.Property(x => x.DeploymentName).HasMaxLength(100);
        builder.Property(x => x.EstimatedCostUsd).HasPrecision(10, 6);
        builder.Property(x => x.CorrelationId).HasMaxLength(100);
        builder.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(120).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(64);
        builder.Property(x => x.CorrelationId).HasMaxLength(100);
        builder.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
    }
}

public class LinkedInConnectionConfiguration : IEntityTypeConfiguration<LinkedInConnection>
{
    public void Configure(EntityTypeBuilder<LinkedInConnection> builder)
    {
        builder.ToTable("LinkedInConnections");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.UserId).IsUnique();
        builder.Property(x => x.LinkedInMemberId).HasMaxLength(150);
        builder.Property(x => x.MemberName).HasMaxLength(200);
        builder.Property(x => x.MemberEmail).HasMaxLength(256);
        builder.Property(x => x.Scopes).HasMaxLength(500);
    }
}

public class PromptTemplateConfiguration : IEntityTypeConfiguration<PromptTemplate>
{
    public void Configure(EntityTypeBuilder<PromptTemplate> builder)
    {
        builder.ToTable("PromptTemplates");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => new { x.UserId, x.Key });
    }
}

public class JobOpportunityConfiguration : IEntityTypeConfiguration<JobOpportunity>
{
    public void Configure(EntityTypeBuilder<JobOpportunity> builder)
    {
        builder.ToTable("JobOpportunities");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.JobTitle).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CompanyName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.JobUrl).HasMaxLength(1000);
        builder.Property(x => x.Location).HasMaxLength(200);
        builder.Property(x => x.MatchScore).HasPrecision(5, 2);
        builder.HasQueryFilter(x => !x.IsDeleted);
        builder.HasIndex(x => new { x.UserId, x.Status });
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => x.UserId);
    }
}

public class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
{
    public void Configure(EntityTypeBuilder<AppSetting> builder)
    {
        builder.ToTable("AppSettings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(80).IsRequired();
        builder.HasIndex(x => new { x.UserId, x.Key }).IsUnique();
    }
}
