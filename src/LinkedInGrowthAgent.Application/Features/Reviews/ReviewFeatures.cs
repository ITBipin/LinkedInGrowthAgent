using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Features.Reviews;

public record AIReviewDto(
    Guid Id,
    Guid PostId,
    Guid PostVersionId,
    decimal OverallScore,
    decimal TechnicalAccuracyScore,
    decimal AudienceRelevanceScore,
    decimal ReadabilityScore,
    decimal OriginalityScore,
    decimal ProfessionalToneScore,
    decimal CareerAlignmentScore,
    decimal ThresholdUsed,
    bool PassedThreshold,
    bool RequiresHumanVerification,
    SourceVerificationStatus SourceVerificationStatus,
    bool RepetitionDetected,
    IReadOnlyList<string> ImprovementSuggestions,
    IReadOnlyList<string> PotentialFactualErrors,
    IReadOnlyList<string> UnsupportedClaims,
    DateTime ReviewedAtUtc);

public record RunAIReviewCommand(Guid PostId, Guid? PostVersionId = null, decimal? ThresholdOverride = null) : IRequest<AIReviewDto>;
public record GetPostReviewsQuery(Guid PostId) : IRequest<IReadOnlyList<AIReviewDto>>;

internal sealed class AIReviewModelResponse
{
    public decimal TechnicalAccuracyScore { get; set; }
    public decimal AudienceRelevanceScore { get; set; }
    public decimal ReadabilityScore { get; set; }
    public decimal OriginalityScore { get; set; }
    public decimal ProfessionalToneScore { get; set; }
    public decimal CareerAlignmentScore { get; set; }
    public bool RequiresHumanVerification { get; set; } = true;
    public string SourceVerificationStatus { get; set; } = "PartiallyVerified";
    public List<string> ImprovementSuggestions { get; set; } = new();
    public List<string> PotentialFactualErrors { get; set; } = new();
    public List<string> UnsupportedClaims { get; set; } = new();
}

public static class ReviewMapper
{
    public static AIReviewDto Map(AIReview r) => new(
        r.Id,
        r.PostId,
        r.PostVersionId,
        r.OverallScore,
        r.TechnicalAccuracyScore,
        r.AudienceRelevanceScore,
        r.ReadabilityScore,
        r.OriginalityScore,
        r.ProfessionalToneScore,
        r.CareerAlignmentScore,
        r.ThresholdUsed,
        r.PassedThreshold,
        r.RequiresHumanVerification,
        r.SourceVerificationStatus,
        r.RepetitionDetected,
        JsonSerializer.Deserialize<List<string>>(r.ImprovementSuggestionsJson) ?? new List<string>(),
        JsonSerializer.Deserialize<List<string>>(r.PotentialFactualErrorsJson) ?? new List<string>(),
        JsonSerializer.Deserialize<List<string>>(r.UnsupportedClaimsJson) ?? new List<string>(),
        r.ReviewedAtUtc);
}

public class ReviewHandlers :
    IRequestHandler<RunAIReviewCommand, AIReviewDto>,
    IRequestHandler<GetPostReviewsQuery, IReadOnlyList<AIReviewDto>>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAIClient _aiClient;
    private readonly IAuditService _audit;

    public ReviewHandlers(IApplicationDbContext db, ICurrentUserService currentUser, IAIClient aiClient, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _aiClient = aiClient;
        _audit = audit;
    }

    public async Task<AIReviewDto> Handle(RunAIReviewCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await _db.Posts
            .Include(p => p.Versions)
            .FirstOrDefaultAsync(p => p.Id == request.PostId && p.UserId == userId && !p.IsDeleted, cancellationToken)
            ?? throw new AppException("Post not found.", 404, "NOT_FOUND");

        var version = request.PostVersionId.HasValue
            ? post.Versions.FirstOrDefault(v => v.Id == request.PostVersionId.Value)
            : post.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();

        if (version is null)
            throw new AppException("No post version found to review.", 400, "NO_VERSION");

        var thresholdSetting = await _db.AppSettings
            .FirstOrDefaultAsync(s => s.UserId == userId && s.Key == "AIReviewThreshold", cancellationToken);
        var threshold = request.ThresholdOverride
            ?? (thresholdSetting is not null && decimal.TryParse(thresholdSetting.Value, out var parsed) ? parsed : 80m);

        // Repetition detection against recent user posts
        var recentTitles = await _db.PostVersions
            .Where(v => v.PostId != post.Id && v.CreatedByUserId == userId)
            .OrderByDescending(v => v.CreatedAtUtc)
            .Take(20)
            .Select(v => v.Title)
            .ToListAsync(cancellationToken);

        bool repetitionDetected = recentTitles.Any(t =>
            string.Equals(t.Trim(), version.Title.Trim(), StringComparison.OrdinalIgnoreCase) ||
            ComputeJaccardSimilarity(t, version.Title) >= 0.72);

        if (post.Status == PostStatus.Draft)
            post.MarkAIReviewPending();

        var prompt = $@"Evaluate this LinkedIn technical post strictly using this 100-point rubric:
- technicalAccuracyScore: max 30
- audienceRelevanceScore: max 20
- readabilityScore: max 15
- originalityScore: max 15
- professionalToneScore: max 10
- careerAlignmentScore: max 10

IMPORTANT: An AI quality score is NEVER proof of factual correctness. Flag ANY unverified technical claim, benchmark, or version behavior for human verification.

Post Title: {version.Title}
Hook: {version.OpeningHook}
MainContent: {version.MainContent}
PracticalExample: {version.PracticalExample}
CallToAction: {version.CallToAction}
SourceUrls: {version.SourceUrlsJson}
TargetAudience: {version.TargetAudience}

Return STRICT JSON:
{{
  ""technicalAccuracyScore"": 26,
  ""audienceRelevanceScore"": 18,
  ""readabilityScore"": 13,
  ""originalityScore"": 13,
  ""professionalToneScore"": 9,
  ""careerAlignmentScore"": 9,
  ""requiresHumanVerification"": true,
  ""sourceVerificationStatus"": ""Verified|PartiallyVerified|Unverified|NotApplicable"",
  ""improvementSuggestions"": [""...""],
  ""potentialFactualErrors"": [],
  ""unsupportedClaims"": []
}}";

        var aiResult = await _aiClient.GenerateStructuredJsonAsync<AIReviewModelResponse>(
            "ContentQualityReview",
            "You are a strict principal .NET & AI engineering reviewer. Be skeptical of unsupported claims. Return valid JSON only.",
            prompt, 0.2, 1400, cancellationToken);

        _db.AIUsageLogs.Add(new AIUsageLog
        {
            UserId = userId,
            OperationType = "ContentQualityReview",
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

        var tech = Math.Clamp(aiResult.Data.TechnicalAccuracyScore, 0, 30);
        var rel = Math.Clamp(aiResult.Data.AudienceRelevanceScore, 0, 20);
        var read = Math.Clamp(aiResult.Data.ReadabilityScore, 0, 15);
        var orig = Math.Clamp(aiResult.Data.OriginalityScore, 0, 15);
        var tone = Math.Clamp(aiResult.Data.ProfessionalToneScore, 0, 10);
        var career = Math.Clamp(aiResult.Data.CareerAlignmentScore, 0, 10);
        var overall = tech + rel + read + orig + tone + career;

        Enum.TryParse<SourceVerificationStatus>(aiResult.Data.SourceVerificationStatus, true, out var srcStatus);
        var hasSources = version.SourceUrlsJson != "[]" && !string.IsNullOrWhiteSpace(version.SourceUrlsJson);
        if (!hasSources && srcStatus == SourceVerificationStatus.Verified)
            srcStatus = SourceVerificationStatus.Unverified;

        bool needsHuman = aiResult.Data.RequiresHumanVerification
            || aiResult.Data.UnsupportedClaims.Count > 0
            || aiResult.Data.PotentialFactualErrors.Count > 0
            || srcStatus == SourceVerificationStatus.Unverified;

        var review = new AIReview
        {
            PostId = post.Id,
            PostVersionId = version.Id,
            OverallScore = overall,
            TechnicalAccuracyScore = tech,
            AudienceRelevanceScore = rel,
            ReadabilityScore = read,
            OriginalityScore = orig,
            ProfessionalToneScore = tone,
            CareerAlignmentScore = career,
            ThresholdUsed = threshold,
            PassedThreshold = overall >= threshold,
            RequiresHumanVerification = needsHuman,
            SourceVerificationStatus = srcStatus,
            RepetitionDetected = repetitionDetected,
            ImprovementSuggestionsJson = JsonSerializer.Serialize(aiResult.Data.ImprovementSuggestions),
            PotentialFactualErrorsJson = JsonSerializer.Serialize(aiResult.Data.PotentialFactualErrors),
            UnsupportedClaimsJson = JsonSerializer.Serialize(aiResult.Data.UnsupportedClaims),
            RawModelResponseJson = aiResult.RawJson,
            ReviewedAtUtc = DateTime.UtcNow
        };

        _db.AIReviews.Add(review);
        post.MarkAIReviewed();
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(userId, "AIReview", review.Id.ToString(), "AIReviewCompleted",
            new { post.Id, version.VersionNumber, OverallScore = overall, review.PassedThreshold }, cancellationToken);

        return ReviewMapper.Map(review);
    }

    public async Task<IReadOnlyList<AIReviewDto>> Handle(GetPostReviewsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var reviews = await _db.AIReviews
            .Include(r => r.Post)
            .Where(r => r.PostId == request.PostId && r.Post.UserId == userId)
            .OrderByDescending(r => r.ReviewedAtUtc)
            .ToListAsync(cancellationToken);

        return reviews.Select(ReviewMapper.Map).ToList();
    }

    public static double ComputeJaccardSimilarity(string a, string b)
    {
        var setA = a.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var setB = b.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        if (setA.Count == 0 || setB.Count == 0) return 0;
        var intersection = setA.Intersect(setB).Count();
        var union = setA.Union(setB).Count();
        return (double)intersection / union;
    }
}
