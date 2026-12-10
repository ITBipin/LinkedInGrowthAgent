using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;

namespace LinkedInGrowthAgent.Application.Features.Recommendations;

public record GrowthRecommendationsDto(
    IReadOnlyList<string> TopPerformingTopics,
    IReadOnlyList<string> BestFormats,
    IReadOnlyList<string> UnderrepresentedPillars,
    IReadOnlyList<string> RepetitiveTopicWarnings,
    IReadOnlyList<string> NextContentSuggestions,
    string StrategicSummary,
    string DisclaimerNote,
    DateTime GeneratedAtUtc);

public record GenerateGrowthRecommendationsQuery : IRequest<GrowthRecommendationsDto>;

internal sealed class RecommendationsAIResponse
{
    public List<string> TopPerformingTopics { get; set; } = new();
    public List<string> BestFormats { get; set; } = new();
    public List<string> UnderrepresentedPillars { get; set; } = new();
    public List<string> RepetitiveTopicWarnings { get; set; } = new();
    public List<string> NextContentSuggestions { get; set; } = new();
    public string StrategicSummary { get; set; } = string.Empty;
}

public class RecommendationHandlers : IRequestHandler<GenerateGrowthRecommendationsQuery, GrowthRecommendationsDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAIClient _aiClient;

    public RecommendationHandlers(IApplicationDbContext db, ICurrentUserService currentUser, IAIClient aiClient)
    {
        _db = db;
        _currentUser = currentUser;
        _aiClient = aiClient;
    }

    public async Task<GrowthRecommendationsDto> Handle(GenerateGrowthRecommendationsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");

        var pillars = await _db.ContentPillars.Where(p => p.UserId == userId && p.IsActive).ToListAsync(cancellationToken);
        var posts = await _db.Posts
            .Include(p => p.ContentPillar)
            .Include(p => p.Versions)
            .Include(p => p.PublishedPosts).ThenInclude(pp => pp.PostMetrics)
            .Where(p => p.UserId == userId && !p.IsDeleted)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Take(40)
            .ToListAsync(cancellationToken);

        var pillarCoverage = pillars.Select(p => new
        {
            p.Name,
            p.TargetPercentage,
            ActualCount = posts.Count(x => x.ContentPillarId == p.Id)
        });

        var postSummary = posts.Select(p =>
        {
            var latestVer = p.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
            var latestMetric = p.PublishedPosts.SelectMany(pp => pp.PostMetrics).OrderByDescending(m => m.SnapshotAtUtc).FirstOrDefault();
            return new
            {
                Title = latestVer?.Title ?? "Untitled",
                Pillar = p.ContentPillar?.Name ?? "None",
                Format = p.Format.ToString(),
                Impressions = latestMetric?.Impressions ?? 0,
                EngagementRate = latestMetric?.EngagementRate ?? 0m
            };
        });

        var prompt = $@"Analyze the author's historical LinkedIn content mix and metrics to produce actionable editorial recommendations.
NEVER promise guaranteed follower growth or invent metrics.

Target vs Actual Content Pillars:
{JsonSerializer.Serialize(pillarCoverage)}

Recent Posts & Metrics:
{JsonSerializer.Serialize(postSummary)}

Return STRICT JSON:
{{
  ""topPerformingTopics"": [""...""],
  ""bestFormats"": [""...""],
  ""underrepresentedPillars"": [""...""],
  ""repetitiveTopicWarnings"": [""...""],
  ""nextContentSuggestions"": [""...""],
  ""strategicSummary"": ""...""
}}";

        var aiResult = await _aiClient.GenerateStructuredJsonAsync<RecommendationsAIResponse>(
            "GrowthRecommendation",
            "You are an analytical LinkedIn technical content strategist. Base insights strictly on provided data; never promise guaranteed follower growth.",
            prompt, 0.35, 1300, cancellationToken);

        return new GrowthRecommendationsDto(
            aiResult.Data.TopPerformingTopics,
            aiResult.Data.BestFormats,
            aiResult.Data.UnderrepresentedPillars,
            aiResult.Data.RepetitiveTopicWarnings,
            aiResult.Data.NextContentSuggestions,
            aiResult.Data.StrategicSummary,
            "Recommendations are based on available historical data and content distribution. Engagement and follower growth depend on audience reception and cannot be guaranteed.",
            DateTime.UtcNow);
    }
}
