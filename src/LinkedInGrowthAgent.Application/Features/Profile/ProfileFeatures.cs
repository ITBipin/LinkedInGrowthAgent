using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;

namespace LinkedInGrowthAgent.Application.Features.Profile;

public record SkillItemDto(string Name, string Category, string ProficiencyLevel, int YearsUsed, bool IsPrimary);
public record TargetAudienceItemDto(Guid? Id, string Name, string Description, int PriorityOrder, bool IsActive);

public record ProfessionalProfileDto(
    Guid Id,
    string FullName,
    string ProfessionalHeadline,
    string ProfessionalSummary,
    int YearsOfExperience,
    string CurrentDesignation,
    string CurrentCompany,
    string CareerGoals,
    IReadOnlyList<string> TargetJobRoles,
    IReadOnlyList<string> TargetLocations,
    string ContentPreferences,
    string PreferredWritingTone,
    string Timezone,
    IReadOnlyList<SkillItemDto> Skills,
    IReadOnlyList<TargetAudienceItemDto> TargetAudiences);

public record GetProfileQuery : IRequest<ProfessionalProfileDto>;

public record UpdateProfileCommand(
    string FullName,
    string ProfessionalHeadline,
    string ProfessionalSummary,
    int YearsOfExperience,
    string CurrentDesignation,
    string CurrentCompany,
    string CareerGoals,
    IReadOnlyList<string> TargetJobRoles,
    IReadOnlyList<string> TargetLocations,
    string ContentPreferences,
    string PreferredWritingTone,
    string Timezone,
    IReadOnlyList<SkillItemDto> Skills,
    IReadOnlyList<TargetAudienceItemDto> TargetAudiences) : IRequest<ProfessionalProfileDto>;

public class UpdateProfileCommandValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ProfessionalHeadline).NotEmpty().MaximumLength(400);
        RuleFor(x => x.YearsOfExperience).InclusiveBetween(0, 60);
        RuleFor(x => x.CurrentDesignation).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Timezone).NotEmpty().MaximumLength(100);
    }
}

public class ProfileHandlers :
    IRequestHandler<GetProfileQuery, ProfessionalProfileDto>,
    IRequestHandler<UpdateProfileCommand, ProfessionalProfileDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public ProfileHandlers(IApplicationDbContext db, ICurrentUserService currentUser, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<ProfessionalProfileDto> Handle(GetProfileQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var profile = await LoadOrCreateProfileAsync(userId, cancellationToken);
        return MapToDto(profile);
    }

    public async Task<ProfessionalProfileDto> Handle(UpdateProfileCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var profile = await LoadOrCreateProfileAsync(userId, cancellationToken);

        profile.FullName = request.FullName.Trim();
        profile.ProfessionalHeadline = request.ProfessionalHeadline.Trim();
        profile.ProfessionalSummary = request.ProfessionalSummary.Trim();
        profile.YearsOfExperience = request.YearsOfExperience;
        profile.CurrentDesignation = request.CurrentDesignation.Trim();
        profile.CurrentCompany = request.CurrentCompany.Trim();
        profile.CareerGoals = request.CareerGoals.Trim();
        profile.TargetJobRolesJson = JsonSerializer.Serialize(request.TargetJobRoles);
        profile.TargetLocationsJson = JsonSerializer.Serialize(request.TargetLocations);
        profile.ContentPreferences = request.ContentPreferences.Trim();
        profile.PreferredWritingTone = request.PreferredWritingTone.Trim();
        profile.Timezone = request.Timezone.Trim();
        profile.UpdatedAtUtc = DateTime.UtcNow;

        // Sync Skills
        var existingLinks = await _db.ProfileSkills
            .Where(ps => ps.ProfessionalProfileId == profile.Id)
            .ToListAsync(cancellationToken);
        _db.ProfileSkills.RemoveRange(existingLinks);

        var normalizedInputs = request.Skills
            .Where(s => !string.IsNullOrWhiteSpace(s.Name))
            .DistinctBy(s => s.Name.Trim().ToLowerInvariant())
            .ToList();

        var existingSkills = await _db.Skills.ToListAsync(cancellationToken);
        foreach (var item in normalizedInputs)
        {
            var norm = item.Name.Trim().ToLowerInvariant();
            var skill = existingSkills.FirstOrDefault(s => s.NormalizedName == norm);
            if (skill is null)
            {
                skill = new Skill
                {
                    Name = item.Name.Trim(),
                    NormalizedName = norm,
                    Category = string.IsNullOrWhiteSpace(item.Category) ? "Technical" : item.Category.Trim()
                };
                _db.Skills.Add(skill);
                existingSkills.Add(skill);
            }

            _db.ProfileSkills.Add(new ProfileSkill
            {
                ProfessionalProfileId = profile.Id,
                SkillId = skill.Id,
                Skill = skill,
                ProficiencyLevel = string.IsNullOrWhiteSpace(item.ProficiencyLevel) ? "Expert" : item.ProficiencyLevel,
                YearsUsed = item.YearsUsed,
                IsPrimary = item.IsPrimary
            });
        }

        // Sync Target Audiences
        var existingAudiences = await _db.TargetAudiences
            .Where(t => t.ProfessionalProfileId == profile.Id)
            .ToListAsync(cancellationToken);
        _db.TargetAudiences.RemoveRange(existingAudiences);

        foreach (var aud in request.TargetAudiences.Where(a => !string.IsNullOrWhiteSpace(a.Name)))
        {
            _db.TargetAudiences.Add(new TargetAudience
            {
                ProfessionalProfileId = profile.Id,
                Name = aud.Name.Trim(),
                Description = aud.Description?.Trim() ?? string.Empty,
                PriorityOrder = aud.PriorityOrder,
                IsActive = aud.IsActive
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "ProfessionalProfile", profile.Id.ToString(), "ProfileUpdated",
            new { profile.FullName, profile.CurrentDesignation }, cancellationToken);

        var reloaded = await LoadOrCreateProfileAsync(userId, cancellationToken);
        return MapToDto(reloaded);
    }

    private async Task<ProfessionalProfile> LoadOrCreateProfileAsync(Guid userId, CancellationToken ct)
    {
        var profile = await _db.ProfessionalProfiles
            .Include(p => p.ProfileSkills).ThenInclude(ps => ps.Skill)
            .Include(p => p.TargetAudiences)
            .FirstOrDefaultAsync(p => p.UserId == userId && !p.IsDeleted, ct);

        if (profile is not null) return profile;

        profile = new ProfessionalProfile
        {
            UserId = userId,
            FullName = _currentUser.Email ?? "Technical Lead",
            ProfessionalHeadline = "Senior Full Stack .NET Developer / Technical Lead | AI + .NET Application Engineering",
            ProfessionalSummary = "9-10 years building scalable .NET, Azure, Microservices, Angular, and AI solutions.",
            YearsOfExperience = 9,
            CurrentDesignation = "Senior Full Stack .NET Developer / Technical Lead",
            CurrentCompany = "",
            CareerGoals = "AI + .NET Application Engineering, Technical Leadership, Solution Architecture",
            TargetJobRolesJson = JsonSerializer.Serialize(new[] { "Technical Lead", "Lead Full Stack .NET Developer", "Senior .NET Architect", "AI Application Engineer", "AI Solution Architect" }),
            TargetLocationsJson = JsonSerializer.Serialize(new[] { "India", "USA", "UK" }),
            ContentPreferences = "Practical technical explanations, real-world examples, clean architecture, AI + .NET",
            PreferredWritingTone = "Natural professional English, human-like, practical, zero hype, minimal emojis",
            Timezone = "Asia/Kolkata"
        };

        _db.ProfessionalProfiles.Add(profile);
        await _db.SaveChangesAsync(ct);
        return profile;
    }

    private static ProfessionalProfileDto MapToDto(ProfessionalProfile p)
    {
        var roles = JsonSerializer.Deserialize<List<string>>(p.TargetJobRolesJson) ?? new List<string>();
        var locs = JsonSerializer.Deserialize<List<string>>(p.TargetLocationsJson) ?? new List<string>();

        return new ProfessionalProfileDto(
            p.Id,
            p.FullName,
            p.ProfessionalHeadline,
            p.ProfessionalSummary,
            p.YearsOfExperience,
            p.CurrentDesignation,
            p.CurrentCompany,
            p.CareerGoals,
            roles,
            locs,
            p.ContentPreferences,
            p.PreferredWritingTone,
            p.Timezone,
            p.ProfileSkills.Select(ps => new SkillItemDto(ps.Skill.Name, ps.Skill.Category, ps.ProficiencyLevel, ps.YearsUsed, ps.IsPrimary)).ToList(),
            p.TargetAudiences.OrderBy(t => t.PriorityOrder).Select(t => new TargetAudienceItemDto(t.Id, t.Name, t.Description, t.PriorityOrder, t.IsActive)).ToList());
    }
}
