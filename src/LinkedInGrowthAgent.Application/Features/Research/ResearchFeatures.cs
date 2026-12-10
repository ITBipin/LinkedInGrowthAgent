using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Features.Research;

public record ResearchTopicDto(
    Guid Id,
    Guid? ContentPillarId,
    string? ContentPillarName,
    string Title,
    string Summary,
    string SourceName,
    string SourceUrl,
    DateTime PublishedAtUtc,
    decimal RelevanceScore,
    decimal FreshnessScore,
    IReadOnlyList<string> SuggestedPostAngles,
    ResearchTopicStatus Status,
    DateTime CreatedAtUtc);

public record ContentIdeaDto(
    Guid Id,
    Guid? ResearchTopicId,
    Guid? ContentPillarId,
    string? ContentPillarName,
    string Title,
    string Angle,
    string TargetAudience,
    ContentType ContentType,
    ContentFormat Format,
    decimal PriorityScore,
    ContentIdeaStatus Status,
    DateTime CreatedAtUtc);

public record GetResearchTopicsQuery(int Page = 1, int PageSize = 20, ResearchTopicStatus? Status = null, string? Search = null)
    : IRequest<PagedResult<ResearchTopicDto>>;

public record GetResearchTopicByIdQuery(Guid Id) : IRequest<ResearchTopicDto>;
public record DiscoverResearchTopicsCommand(string? FocusKeyword = null) : IRequest<IReadOnlyList<ResearchTopicDto>>;
public record GenerateIdeasFromTopicCommand(Guid TopicId, int Count = 3) : IRequest<IReadOnlyList<ContentIdeaDto>>;
public record GetContentIdeasQuery(int Page = 1, int PageSize = 20, ContentIdeaStatus? Status = null) : IRequest<PagedResult<ContentIdeaDto>>;

internal sealed class ResearchAISummaryResponse
{
    public string Summary { get; set; } = string.Empty;
    public decimal RelevanceScore { get; set; }
    public List<string> SuggestedPostAngles { get; set; } = new();
    public string RecommendedPillar { get; set; } = string.Empty;
}

internal sealed class ContentIdeasAIResponse
{
    public List<GeneratedIdeaItem> Ideas { get; set; } = new();
}

internal sealed class GeneratedIdeaItem
{
    public string Title { get; set; } = string.Empty;
    public string Angle { get; set; } = string.Empty;
    public string TargetAudience { get; set; } = string.Empty;
    public string ContentType { get; set; } = "EducationalTechnical";
    public string Format { get; set; } = "MediumPost";
    public decimal PriorityScore { get; set; } = 80m;
}

public class ResearchHandlers :
    IRequestHandler<GetResearchTopicsQuery, PagedResult<ResearchTopicDto>>,
    IRequestHandler<GetResearchTopicByIdQuery, ResearchTopicDto>,
    IRequestHandler<DiscoverResearchTopicsCommand, IReadOnlyList<ResearchTopicDto>>,
    IRequestHandler<GenerateIdeasFromTopicCommand, IReadOnlyList<ContentIdeaDto>>,
    IRequestHandler<GetContentIdeasQuery, PagedResult<ContentIdeaDto>>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IResearchFeedClient _feedClient;
    private readonly IAIClient _aiClient;
    private readonly IPromptInjectionGuard _guard;
    private readonly IAuditService _audit;

    public ResearchHandlers(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IResearchFeedClient feedClient,
        IAIClient aiClient,
        IPromptInjectionGuard guard,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _feedClient = feedClient;
        _aiClient = aiClient;
        _guard = guard;
        _audit = audit;
    }

    public async Task<PagedResult<ResearchTopicDto>> Handle(GetResearchTopicsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var query = _db.ResearchTopics
            .Include(t => t.ContentPillar)
            .Where(t => t.UserId == userId);

        if (request.Status.HasValue)
            query = query.Where(t => t.Status == request.Status.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(t => t.Title.Contains(term) || t.Summary.Contains(term) || t.SourceName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(t => t.RelevanceScore)
            .ThenByDescending(t => t.PublishedAtUtc)
            .Skip((Math.Max(1, request.Page) - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ResearchTopicDto>
        {
            Items = items.Select(MapTopic).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }

    public async Task<ResearchTopicDto> Handle(GetResearchTopicByIdQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var topic = await _db.ResearchTopics
            .Include(t => t.ContentPillar)
            .FirstOrDefaultAsync(t => t.Id == request.Id && t.UserId == userId, cancellationToken)
            ?? throw new AppException("Research topic not found.", 404, "NOT_FOUND");

        return MapTopic(topic);
    }

    public async Task<IReadOnlyList<ResearchTopicDto>> Handle(DiscoverResearchTopicsCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var rawTopics = await _feedClient.FetchRecentTopicsAsync(cancellationToken);
        var pillars = await _db.ContentPillars.Where(p => p.UserId == userId && p.IsActive).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.FocusKeyword))
        {
            var kw = request.FocusKeyword.Trim();
            var filtered = rawTopics.Where(r =>
                r.Title.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                r.Summary.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                r.SuggestedCategory.Contains(kw, StringComparison.OrdinalIgnoreCase)).ToList();
            if (filtered.Count > 0) rawTopics = filtered;
        }

        var existingIdentities = await _db.ResearchTopics
            .Where(t => t.UserId == userId)
            .Select(t => t.NormalizedSourceIdentity)
            .ToListAsync(cancellationToken);
        var existingSet = existingIdentities.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var created = new List<ResearchTopic>();
        foreach (var item in rawTopics.Take(12))
        {
            var normId = ComputeSourceIdentity(userId, item.SourceUrl, item.Title);
            if (existingSet.Contains(normId)) continue;

            var safeTitle = _guard.SanitizeUntrustedInput(item.Title, 300);
            var safeSummary = _guard.SanitizeUntrustedInput(item.Summary, 1200);

            var aiPrompt = $"Summarize this technical article for a Senior .NET & AI Lead audience and suggest 3 practical LinkedIn post angles.\nTitle: {safeTitle}\nSource: {item.SourceName}\nSummary: {safeSummary}\nReturn JSON with fields: summary, relevanceScore (0-100), suggestedPostAngles (array of strings), recommendedPillar.";
            var aiResult = await _aiClient.GenerateStructuredJsonAsync<ResearchAISummaryResponse>(
                "ResearchSummarization",
                "You are a technical research analyst specializing in .NET, Azure, Microservices, System Design, and Applied AI. Respond strictly in valid JSON. Never fabricate claims beyond the source summary.",
                aiPrompt,
                0.3,
                900,
                cancellationToken);

            _db.AIUsageLogs.Add(new AIUsageLog
            {
                UserId = userId,
                OperationType = "ResearchSummarization",
                Provider = aiResult.Usage.Provider,
                DeploymentName = aiResult.Usage.DeploymentName,
                PromptTokens = aiResult.Usage.PromptTokens,
                CompletionTokens = aiResult.Usage.CompletionTokens,
                TotalTokens = aiResult.Usage.TotalTokens,
                EstimatedCostUsd = aiResult.Usage.EstimatedCostUsd,
                DurationMs = aiResult.Usage.DurationMs,
                Success = true,
                CorrelationId = _currentUser.CorrelationId
            });

            var daysOld = Math.Max(0, (DateTime.UtcNow - item.PublishedAtUtc).TotalDays);
            var freshness = Math.Max(20m, Math.Round((decimal)(100.0 - daysOld * 3.0), 1));
            var matchedPillar = pillars.FirstOrDefault(p =>
                p.Name.Contains(item.SuggestedCategory, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(aiResult.Data.RecommendedPillar) && p.Name.Contains(aiResult.Data.RecommendedPillar, StringComparison.OrdinalIgnoreCase)))
                ?? pillars.FirstOrDefault();

            var topic = new ResearchTopic
            {
                UserId = userId,
                ContentPillarId = matchedPillar?.Id,
                ContentPillar = matchedPillar,
                Title = safeTitle,
                Summary = string.IsNullOrWhiteSpace(aiResult.Data.Summary) ? safeSummary : aiResult.Data.Summary,
                SourceName = item.SourceName,
                SourceUrl = item.SourceUrl,
                NormalizedSourceIdentity = normId,
                PublishedAtUtc = item.PublishedAtUtc,
                RelevanceScore = aiResult.Data.RelevanceScore > 0 ? Math.Clamp(aiResult.Data.RelevanceScore, 0, 100) : 82m,
                FreshnessScore = freshness,
                SuggestedPostAnglesJson = JsonSerializer.Serialize(aiResult.Data.SuggestedPostAngles.Count > 0
                    ? aiResult.Data.SuggestedPostAngles
                    : new List<string> { $"Practical architecture takeaways from {safeTitle}" }),
                Status = ResearchTopicStatus.Discovered
            };

            _db.ResearchTopics.Add(topic);
            existingSet.Add(normId);
            created.Add(topic);
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "ResearchTopic", "Batch", "TopicsDiscovered", new { Count = created.Count }, cancellationToken);

        return created.Select(MapTopic).ToList();
    }

    public async Task<IReadOnlyList<ContentIdeaDto>> Handle(GenerateIdeasFromTopicCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var topic = await _db.ResearchTopics
            .Include(t => t.ContentPillar)
            .FirstOrDefaultAsync(t => t.Id == request.TopicId && t.UserId == userId, cancellationToken)
            ?? throw new AppException("Research topic not found.", 404, "NOT_FOUND");

        var prompt = $"Based on this verified technical topic, generate {Math.Clamp(request.Count, 1, 5)} LinkedIn content ideas.\nTopic: {topic.Title}\nSummary: {topic.Summary}\nSource: {topic.SourceUrl}\nReturn JSON object {{ \"ideas\": [ {{ \"title\": \"...\", \"angle\": \"...\", \"targetAudience\": \"...\", \"contentType\": \"EducationalTechnical\", \"format\": \"MediumPost\", \"priorityScore\": 85 }} ] }}.";

        var aiResult = await _aiClient.GenerateStructuredJsonAsync<ContentIdeasAIResponse>(
            "ContentIdeaGeneration",
            "You are a LinkedIn technical content strategist for a Senior .NET & AI Lead. Respond with valid JSON only.",
            prompt,
            0.5,
            1200,
            cancellationToken);

        _db.AIUsageLogs.Add(new AIUsageLog
        {
            UserId = userId,
            OperationType = "ContentIdeaGeneration",
            Provider = aiResult.Usage.Provider,
            DeploymentName = aiResult.Usage.DeploymentName,
            PromptTokens = aiResult.Usage.PromptTokens,
            CompletionTokens = aiResult.Usage.CompletionTokens,
            TotalTokens = aiResult.Usage.TotalTokens,
            EstimatedCostUsd = aiResult.Usage.EstimatedCostUsd,
            DurationMs = aiResult.Usage.DurationMs,
            Success = true,
            CorrelationId = _currentUser.CorrelationId
        });

        var createdIdeas = new List<ContentIdea>();
        foreach (var item in aiResult.Data.Ideas)
        {
            Enum.TryParse<ContentType>(item.ContentType, true, out var cType);
            Enum.TryParse<ContentFormat>(item.Format, true, out var cFormat);

            var idea = new ContentIdea
            {
                UserId = userId,
                ResearchTopicId = topic.Id,
                ContentPillarId = topic.ContentPillarId,
                ContentPillar = topic.ContentPillar,
                Title = item.Title,
                Angle = item.Angle,
                TargetAudience = string.IsNullOrWhiteSpace(item.TargetAudience) ? "Senior .NET Developers & Architects" : item.TargetAudience,
                ContentType = cType,
                Format = cFormat,
                PriorityScore = Math.Clamp(item.PriorityScore, 0, 100),
                Status = ContentIdeaStatus.Pending
            };
            _db.ContentIdeas.Add(idea);
            createdIdeas.Add(idea);
        }

        topic.Status = ResearchTopicStatus.IdeaGenerated;
        topic.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return createdIdeas.Select(MapIdea).ToList();
    }

    public async Task<PagedResult<ContentIdeaDto>> Handle(GetContentIdeasQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var query = _db.ContentIdeas
            .Include(i => i.ContentPillar)
            .Where(i => i.UserId == userId);

        if (request.Status.HasValue)
            query = query.Where(i => i.Status == request.Status.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(i => i.PriorityScore)
            .ThenByDescending(i => i.CreatedAtUtc)
            .Skip((Math.Max(1, request.Page) - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ContentIdeaDto>
        {
            Items = items.Select(MapIdea).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }

    private static ResearchTopicDto MapTopic(ResearchTopic t)
    {
        var angles = JsonSerializer.Deserialize<List<string>>(t.SuggestedPostAnglesJson) ?? new List<string>();
        return new ResearchTopicDto(
            t.Id, t.ContentPillarId, t.ContentPillar?.Name, t.Title, t.Summary,
            t.SourceName, t.SourceUrl, t.PublishedAtUtc, t.RelevanceScore, t.FreshnessScore,
            angles, t.Status, t.CreatedAtUtc);
    }

    private static ContentIdeaDto MapIdea(ContentIdea i) =>
        new(i.Id, i.ResearchTopicId, i.ContentPillarId, i.ContentPillar?.Name,
            i.Title, i.Angle, i.TargetAudience, i.ContentType, i.Format,
            i.PriorityScore, i.Status, i.CreatedAtUtc);

    public static string ComputeSourceIdentity(Guid userId, string url, string title)
    {
        var normalized = $"{userId}:{url.Trim().ToLowerInvariant().TrimEnd('/')}|{title.Trim().ToLowerInvariant()}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
