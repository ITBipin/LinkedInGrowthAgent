using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Services;

namespace LinkedInGrowthAgent.Application.Features.Strategy;

public record ContentPillarDto(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    decimal TargetPercentage,
    string ColorHex,
    int DisplayOrder,
    bool IsActive);

public record PillarUpsertDto(
    Guid? Id,
    string Name,
    string Description,
    decimal TargetPercentage,
    string ColorHex,
    int DisplayOrder,
    bool IsActive);

public record WeeklyPlanDayDto(
    string DayOfWeek,
    DateTime DateUtc,
    Guid PillarId,
    string PillarName,
    string ColorHex,
    string RecommendedFormat,
    string SuggestedFocus);

public record GetContentPillarsQuery : IRequest<IReadOnlyList<ContentPillarDto>>;
public record UpdateContentPillarsCommand(IReadOnlyList<PillarUpsertDto> Pillars) : IRequest<IReadOnlyList<ContentPillarDto>>;
public record GenerateWeeklyContentPlanQuery(int PostsPerWeek = 5) : IRequest<IReadOnlyList<WeeklyPlanDayDto>>;

public class UpdateContentPillarsValidator : AbstractValidator<UpdateContentPillarsCommand>
{
    public UpdateContentPillarsValidator()
    {
        RuleFor(x => x.Pillars).NotEmpty();
        RuleForEach(x => x.Pillars).ChildRules(p =>
        {
            p.RuleFor(y => y.Name).NotEmpty().MaximumLength(150);
            p.RuleFor(y => y.TargetPercentage).InclusiveBetween(0, 100);
        });
    }
}

public class StrategyHandlers :
    IRequestHandler<GetContentPillarsQuery, IReadOnlyList<ContentPillarDto>>,
    IRequestHandler<UpdateContentPillarsCommand, IReadOnlyList<ContentPillarDto>>,
    IRequestHandler<GenerateWeeklyContentPlanQuery, IReadOnlyList<WeeklyPlanDayDto>>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public StrategyHandlers(IApplicationDbContext db, ICurrentUserService currentUser, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<IReadOnlyList<ContentPillarDto>> Handle(GetContentPillarsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var pillars = await _db.ContentPillars
            .Where(p => p.UserId == userId)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(cancellationToken);

        return pillars.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<ContentPillarDto>> Handle(UpdateContentPillarsCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");

        var candidateEntities = request.Pillars.Select((dto, idx) => new ContentPillar
        {
            Id = dto.Id ?? Guid.NewGuid(),
            UserId = userId,
            Name = dto.Name.Trim(),
            Slug = Slugify(dto.Name),
            Description = dto.Description?.Trim() ?? string.Empty,
            TargetPercentage = dto.TargetPercentage,
            ColorHex = string.IsNullOrWhiteSpace(dto.ColorHex) ? "#0A66C2" : dto.ColorHex.Trim(),
            DisplayOrder = dto.DisplayOrder > 0 ? dto.DisplayOrder : idx + 1,
            IsActive = dto.IsActive
        }).ToList();

        ContentStrategyValidator.EnsureDistributionEquals100(candidateEntities);

        var existing = await _db.ContentPillars.Where(p => p.UserId == userId).ToListAsync(cancellationToken);
        var incomingIds = candidateEntities.Select(c => c.Id).ToHashSet();

        foreach (var old in existing.Where(e => !incomingIds.Contains(e.Id)))
        {
            old.IsActive = false;
            old.TargetPercentage = 0;
        }

        foreach (var candidate in candidateEntities)
        {
            var match = existing.FirstOrDefault(e => e.Id == candidate.Id);
            if (match is null)
            {
                _db.ContentPillars.Add(candidate);
            }
            else
            {
                match.Name = candidate.Name;
                match.Slug = candidate.Slug;
                match.Description = candidate.Description;
                match.TargetPercentage = candidate.TargetPercentage;
                match.ColorHex = candidate.ColorHex;
                match.DisplayOrder = candidate.DisplayOrder;
                match.IsActive = candidate.IsActive;
                match.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "ContentPillar", userId.ToString(), "ContentStrategyUpdated",
            new { PillarCount = candidateEntities.Count(c => c.IsActive) }, cancellationToken);

        var updated = await _db.ContentPillars
            .Where(p => p.UserId == userId)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(cancellationToken);

        return updated.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<WeeklyPlanDayDto>> Handle(GenerateWeeklyContentPlanQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var pillars = await _db.ContentPillars
            .Where(p => p.UserId == userId && p.IsActive && p.TargetPercentage > 0)
            .OrderByDescending(p => p.TargetPercentage)
            .ToListAsync(cancellationToken);

        if (pillars.Count == 0) return Array.Empty<WeeklyPlanDayDto>();

        var postsCount = Math.Clamp(request.PostsPerWeek, 1, 7);
        var startOfWeek = DateTime.UtcNow.Date.AddDays(1);
        var formats = new[] { "Medium Technical Post", "Architecture Carousel", "C# / Code Tip", "System Design Breakdown", "Practical Lessons Post", "Question-Based Discussion", "Short Insight" };

        // Allocate slots proportional to TargetPercentage
        var weightedList = new List<ContentPillar>();
        foreach (var pillar in pillars)
        {
            var slots = Math.Max(1, (int)Math.Round(pillar.TargetPercentage / 100m * postsCount));
            for (int i = 0; i < slots; i++) weightedList.Add(pillar);
        }

        var plan = new List<WeeklyPlanDayDto>();
        for (int i = 0; i < postsCount; i++)
        {
            var date = startOfWeek.AddDays(i);
            var pillar = weightedList[i % weightedList.Count];
            plan.Add(new WeeklyPlanDayDto(
                date.DayOfWeek.ToString(),
                date,
                pillar.Id,
                pillar.Name,
                pillar.ColorHex,
                formats[i % formats.Length],
                $"Practical real-world breakdown aligned with {pillar.Name}"));
        }

        return plan;
    }

    private static ContentPillarDto Map(ContentPillar p) =>
        new(p.Id, p.Name, p.Slug, p.Description, p.TargetPercentage, p.ColorHex, p.DisplayOrder, p.IsActive);

    private static string Slugify(string input) =>
        string.Join("-", input.ToLowerInvariant().Split(new[] { ' ', '/', '+', '&' }, StringSplitOptions.RemoveEmptyEntries));
}
