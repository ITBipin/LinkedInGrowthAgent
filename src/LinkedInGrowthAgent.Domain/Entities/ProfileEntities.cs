using LinkedInGrowthAgent.Domain.Common;

namespace LinkedInGrowthAgent.Domain.Entities;

public class ProfessionalProfile : SoftDeletableEntity
{
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string ProfessionalHeadline { get; set; } = string.Empty;
    public string ProfessionalSummary { get; set; } = string.Empty;
    public int YearsOfExperience { get; set; }
    public string CurrentDesignation { get; set; } = string.Empty;
    public string CurrentCompany { get; set; } = string.Empty;
    public string CareerGoals { get; set; } = string.Empty;
    public string TargetJobRolesJson { get; set; } = "[]";
    public string TargetLocationsJson { get; set; } = "[]";
    public string ContentPreferences { get; set; } = string.Empty;
    public string PreferredWritingTone { get; set; } = string.Empty;
    public string Timezone { get; set; } = "Asia/Kolkata";

    public ICollection<ProfileSkill> ProfileSkills { get; set; } = new List<ProfileSkill>();
    public ICollection<TargetAudience> TargetAudiences { get; set; } = new List<TargetAudience>();
}

public class Skill : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string Category { get; set; } = "Technical";

    public ICollection<ProfileSkill> ProfileSkills { get; set; } = new List<ProfileSkill>();
}

public class ProfileSkill : BaseEntity
{
    public Guid ProfessionalProfileId { get; set; }
    public ProfessionalProfile ProfessionalProfile { get; set; } = null!;
    public Guid SkillId { get; set; }
    public Skill Skill { get; set; } = null!;
    public string ProficiencyLevel { get; set; } = "Expert";
    public int YearsUsed { get; set; }
    public bool IsPrimary { get; set; }
}

public class TargetAudience : BaseEntity
{
    public Guid ProfessionalProfileId { get; set; }
    public ProfessionalProfile ProfessionalProfile { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int PriorityOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
