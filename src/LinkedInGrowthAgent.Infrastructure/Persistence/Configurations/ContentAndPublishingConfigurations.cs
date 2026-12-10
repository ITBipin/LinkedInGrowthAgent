using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using LinkedInGrowthAgent.Domain.Entities;

namespace LinkedInGrowthAgent.Infrastructure.Persistence.Configurations;

public class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        builder.ToTable("Posts");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.UserId, x.Status, x.UpdatedAtUtc });
        builder.HasQueryFilter(x => !x.IsDeleted);

        builder.HasOne(x => x.ContentPillar)
            .WithMany(p => p.Posts)
            .HasForeignKey(x => x.ContentPillarId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.ContentIdea)
            .WithMany(i => i.Posts)
            .HasForeignKey(x => x.ContentIdeaId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.ResearchTopic)
            .WithMany(t => t.Posts)
            .HasForeignKey(x => x.ResearchTopicId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class PostVersionConfiguration : IEntityTypeConfiguration<PostVersion>
{
    public void Configure(EntityTypeBuilder<PostVersion> builder)
    {
        builder.ToTable("PostVersions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(350).IsRequired();
        builder.Property(x => x.OpeningHook).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.MainContent).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.PracticalExample).HasMaxLength(4000);
        builder.Property(x => x.CallToAction).HasMaxLength(1000);
        builder.Property(x => x.SuggestedVisual).HasMaxLength(1500);
        builder.Property(x => x.TargetAudience).HasMaxLength(300);
        builder.Property(x => x.ContentHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.ChangeSummary).HasMaxLength(400);

        // Unique post version per post
        builder.HasIndex(x => new { x.PostId, x.VersionNumber }).IsUnique();

        builder.HasOne(x => x.Post)
            .WithMany(p => p.Versions)
            .HasForeignKey(x => x.PostId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class HashtagConfiguration : IEntityTypeConfiguration<Hashtag>
{
    public void Configure(EntityTypeBuilder<Hashtag> builder)
    {
        builder.ToTable("Hashtags");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Tag).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NormalizedTag).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(80);
        builder.HasIndex(x => x.NormalizedTag).IsUnique();
    }
}

public class PostHashtagConfiguration : IEntityTypeConfiguration<PostHashtag>
{
    public void Configure(EntityTypeBuilder<PostHashtag> builder)
    {
        builder.ToTable("PostHashtags");
        builder.HasKey(x => new { x.PostId, x.HashtagId });

        builder.HasOne(x => x.Post)
            .WithMany(p => p.PostHashtags)
            .HasForeignKey(x => x.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Hashtag)
            .WithMany(h => h.PostHashtags)
            .HasForeignKey(x => x.HashtagId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("MediaAssets");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.BlobPath).HasMaxLength(500).IsRequired();
        builder.Property(x => x.PublicUrl).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.PromptUsed).HasMaxLength(2000);
        builder.HasQueryFilter(x => !x.IsDeleted);

        builder.HasOne(x => x.Post)
            .WithMany(p => p.MediaAssets)
            .HasForeignKey(x => x.PostId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class AIReviewConfiguration : IEntityTypeConfiguration<AIReview>
{
    public void Configure(EntityTypeBuilder<AIReview> builder)
    {
        builder.ToTable("AIReviews");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OverallScore).HasPrecision(5, 2);
        builder.Property(x => x.TechnicalAccuracyScore).HasPrecision(5, 2);
        builder.Property(x => x.AudienceRelevanceScore).HasPrecision(5, 2);
        builder.Property(x => x.ReadabilityScore).HasPrecision(5, 2);
        builder.Property(x => x.OriginalityScore).HasPrecision(5, 2);
        builder.Property(x => x.ProfessionalToneScore).HasPrecision(5, 2);
        builder.Property(x => x.CareerAlignmentScore).HasPrecision(5, 2);
        builder.Property(x => x.ThresholdUsed).HasPrecision(5, 2);
        builder.HasIndex(x => new { x.PostId, x.PostVersionId });

        builder.HasOne(x => x.Post)
            .WithMany(p => p.AIReviews)
            .HasForeignKey(x => x.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.PostVersion)
            .WithMany(v => v.AIReviews)
            .HasForeignKey(x => x.PostVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ApprovalConfiguration : IEntityTypeConfiguration<Approval>
{
    public void Configure(EntityTypeBuilder<Approval> builder)
    {
        builder.ToTable("Approvals");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ApprovedContentHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Comments).HasMaxLength(1500);
        builder.Property(x => x.InvalidationReason).HasMaxLength(500);

        // Unique approval per approved version and approval action
        builder.HasIndex(x => new { x.PostVersionId, x.Action }).IsUnique();

        builder.HasOne(x => x.Post)
            .WithMany(p => p.Approvals)
            .HasForeignKey(x => x.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.PostVersion)
            .WithMany(v => v.Approvals)
            .HasForeignKey(x => x.PostVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class PublishingJobConfiguration : IEntityTypeConfiguration<PublishingJob>
{
    public void Configure(EntityTypeBuilder<PublishingJob> builder)
    {
        builder.ToTable("PublishingJobs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(150).IsRequired();
        builder.Property(x => x.HangfireJobId).HasMaxLength(100);
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.Property(x => x.ExternalRequestPayloadHash).HasMaxLength(128);

        // Unique publishing idempotency key
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.Status, x.ScheduledForUtc });

        builder.HasOne(x => x.Post)
            .WithMany(p => p.PublishingJobs)
            .HasForeignKey(x => x.PostId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class PublishedPostConfiguration : IEntityTypeConfiguration<PublishedPost>
{
    public void Configure(EntityTypeBuilder<PublishedPost> builder)
    {
        builder.ToTable("PublishedPosts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ExternalLinkedInPostId).HasMaxLength(250);
        builder.Property(x => x.ExternalPostUrl).HasMaxLength(1000);

        // Unique external LinkedIn post identifier (filtered index when not null)
        builder.HasIndex(x => x.ExternalLinkedInPostId)
            .IsUnique()
            .HasFilter("[ExternalLinkedInPostId] IS NOT NULL");

        builder.HasOne(x => x.Post)
            .WithMany(p => p.PublishedPosts)
            .HasForeignKey(x => x.PostId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
