using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using LinkedInGrowthAgent.Domain.Entities;

namespace LinkedInGrowthAgent.Infrastructure.Persistence.Configurations;

public class ProfessionalProfileConfiguration : IEntityTypeConfiguration<ProfessionalProfile>
{
    public void Configure(EntityTypeBuilder<ProfessionalProfile> builder)
    {
        builder.ToTable("ProfessionalProfiles");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.UserId).IsUnique();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ProfessionalHeadline).HasMaxLength(400).IsRequired();
        builder.Property(x => x.ProfessionalSummary).HasMaxLength(4000);
        builder.Property(x => x.CurrentDesignation).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CurrentCompany).HasMaxLength(200);
        builder.Property(x => x.Timezone).HasMaxLength(100).HasDefaultValue("Asia/Kolkata");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class SkillConfiguration : IEntityTypeConfiguration<Skill>
{
    public void Configure(EntityTypeBuilder<Skill> builder)
    {
        builder.ToTable("Skills");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.NormalizedName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(80);
        builder.HasIndex(x => x.NormalizedName).IsUnique();
    }
}

public class ProfileSkillConfiguration : IEntityTypeConfiguration<ProfileSkill>
{
    public void Configure(EntityTypeBuilder<ProfileSkill> builder)
    {
        builder.ToTable("ProfileSkills");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.ProfessionalProfileId, x.SkillId }).IsUnique();
        builder.Property(x => x.ProficiencyLevel).HasMaxLength(60);

        builder.HasOne(x => x.ProfessionalProfile)
            .WithMany(p => p.ProfileSkills)
            .HasForeignKey(x => x.ProfessionalProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Skill)
            .WithMany(s => s.ProfileSkills)
            .HasForeignKey(x => x.SkillId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class TargetAudienceConfiguration : IEntityTypeConfiguration<TargetAudience>
{
    public void Configure(EntityTypeBuilder<TargetAudience> builder)
    {
        builder.ToTable("TargetAudiences");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);

        builder.HasOne(x => x.ProfessionalProfile)
            .WithMany(p => p.TargetAudiences)
            .HasForeignKey(x => x.ProfessionalProfileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ContentPillarConfiguration : IEntityTypeConfiguration<ContentPillar>
{
    public void Configure(EntityTypeBuilder<ContentPillar> builder)
    {
        builder.ToTable("ContentPillars");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.TargetPercentage).HasPrecision(5, 2);
        builder.Property(x => x.ColorHex).HasMaxLength(20);
        builder.HasIndex(x => new { x.UserId, x.Slug }).IsUnique();
    }
}

public class ResearchTopicConfiguration : IEntityTypeConfiguration<ResearchTopic>
{
    public void Configure(EntityTypeBuilder<ResearchTopic> builder)
    {
        builder.ToTable("ResearchTopics");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(350).IsRequired();
        builder.Property(x => x.Summary).HasMaxLength(4000);
        builder.Property(x => x.SourceName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.SourceUrl).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.NormalizedSourceIdentity).HasMaxLength(128).IsRequired();
        builder.Property(x => x.RelevanceScore).HasPrecision(5, 2);
        builder.Property(x => x.FreshnessScore).HasPrecision(5, 2);
        builder.HasIndex(x => x.NormalizedSourceIdentity).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.Status, x.PublishedAtUtc });

        builder.HasOne(x => x.ContentPillar)
            .WithMany(p => p.ResearchTopics)
            .HasForeignKey(x => x.ContentPillarId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class ContentIdeaConfiguration : IEntityTypeConfiguration<ContentIdea>
{
    public void Configure(EntityTypeBuilder<ContentIdea> builder)
    {
        builder.ToTable("ContentIdeas");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Angle).HasMaxLength(2000);
        builder.Property(x => x.TargetAudience).HasMaxLength(300);
        builder.Property(x => x.PriorityScore).HasPrecision(5, 2);
        builder.HasIndex(x => new { x.UserId, x.Status });

        builder.HasOne(x => x.ResearchTopic)
            .WithMany(t => t.ContentIdeas)
            .HasForeignKey(x => x.ResearchTopicId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.ContentPillar)
            .WithMany(p => p.ContentIdeas)
            .HasForeignKey(x => x.ContentPillarId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
