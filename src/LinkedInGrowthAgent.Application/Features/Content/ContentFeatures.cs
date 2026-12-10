using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Common;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Features.Content;

public record PostVersionDto(
    Guid Id,
    int VersionNumber,
    string Title,
    string OpeningHook,
    string MainContent,
    string PracticalExample,
    string CallToAction,
    string? SuggestedVisual,
    IReadOnlyList<string> SourceUrls,
    string TargetAudience,
    string ContentHash,
    string ChangeSummary,
    string FormattedLinkedInPreview,
    DateTime CreatedAtUtc);

public record PostSummaryDto(
    Guid Id,
    Guid? ContentPillarId,
    string? ContentPillarName,
    ContentType ContentType,
    ContentFormat Format,
    PostStatus Status,
    int CurrentVersionNumber,
    Guid? ApprovedVersionId,
    DateTime? ScheduledForUtc,
    string LatestTitle,
    string LatestHook,
    decimal? LatestReviewScore,
    bool? PassedReviewThreshold,
    IReadOnlyList<string> Hashtags,
    DateTime UpdatedAtUtc);

public record PostDetailDto(
    Guid Id,
    Guid? ContentPillarId,
    string? ContentPillarName,
    Guid? ContentIdeaId,
    Guid? ResearchTopicId,
    ContentType ContentType,
    ContentFormat Format,
    PostStatus Status,
    int CurrentVersionNumber,
    Guid? ApprovedVersionId,
    bool HasValidActiveApproval,
    DateTime? ScheduledForUtc,
    IReadOnlyList<string> Hashtags,
    PostVersionDto? CurrentVersion,
    IReadOnlyList<PostVersionDto> Versions,
    IReadOnlyList<Reviews.AIReviewDto> Reviews,
    IReadOnlyList<Visuals.MediaAssetDto> MediaAssets,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public record VersionComparisonDto(
    PostVersionDto LeftVersion,
    PostVersionDto RightVersion,
    bool TitleChanged,
    bool HookChanged,
    bool MainContentChanged,
    bool PracticalExampleChanged,
    bool CallToActionChanged);

public record GeneratePostCommand(
    string TopicOrPrompt,
    Guid? ContentPillarId,
    Guid? ContentIdeaId,
    Guid? ResearchTopicId,
    ContentType ContentType = ContentType.EducationalTechnical,
    ContentFormat Format = ContentFormat.MediumPost,
    string? TargetAudienceOverride = null,
    IReadOnlyList<string>? SourceUrls = null,
    bool AutoRunReview = true) : IRequest<PostDetailDto>;

public record UpdatePostCommand(
    Guid PostId,
    string Title,
    string OpeningHook,
    string MainContent,
    string PracticalExample,
    string CallToAction,
    string? SuggestedVisual,
    IReadOnlyList<string> SourceUrls,
    string TargetAudience,
    IReadOnlyList<string> Hashtags,
    string ChangeSummary = "Manual edit") : IRequest<PostDetailDto>;

public enum PostTransformAction
{
    Regenerate = 0,
    Expand = 1,
    Shorten = 2,
    ImproveHook = 3,
    ChangeTone = 4,
    CorrectGrammar = 5,
    AddExamples = 6,
    SimplifyTechnical = 7
}

public record TransformPostCommand(
    Guid PostId,
    PostTransformAction Action,
    string? CustomInstruction = null,
    string? TargetTone = null) : IRequest<PostDetailDto>;

public record SubmitForApprovalCommand(Guid PostId) : IRequest<PostDetailDto>;
public record GetPostsQuery(int Page = 1, int PageSize = 20, PostStatus? Status = null, Guid? PillarId = null, string? Search = null)
    : IRequest<PagedResult<PostSummaryDto>>;
public record GetPostByIdQuery(Guid PostId) : IRequest<PostDetailDto>;
public record ComparePostVersionsQuery(Guid PostId, int LeftVersionNumber, int RightVersionNumber) : IRequest<VersionComparisonDto>;

public class GeneratePostCommandValidator : AbstractValidator<GeneratePostCommand>
{
    public GeneratePostCommandValidator()
    {
        RuleFor(x => x.TopicOrPrompt).NotEmpty().MaximumLength(3000);
    }
}

public class UpdatePostCommandValidator : AbstractValidator<UpdatePostCommand>
{
    public UpdatePostCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.OpeningHook).NotEmpty().MaximumLength(1500);
        RuleFor(x => x.MainContent).NotEmpty().MaximumLength(6000);
        RuleFor(x => x.CallToAction).MaximumLength(1000);
    }
}

internal sealed class GeneratedPostAIResponse
{
    public string Title { get; set; } = string.Empty;
    public string OpeningHook { get; set; } = string.Empty;
    public string MainContent { get; set; } = string.Empty;
    public string PracticalExample { get; set; } = string.Empty;
    public string CallToAction { get; set; } = string.Empty;
    public string SuggestedVisual { get; set; } = string.Empty;
    public List<string> Hashtags { get; set; } = new();
    public List<string> SourceUrls { get; set; } = new();
    public string ContentCategory { get; set; } = string.Empty;
    public string TargetAudience { get; set; } = string.Empty;
    public decimal EstimatedQualityScore { get; set; } = 85m;
}

public class ContentHandlers :
    IRequestHandler<GeneratePostCommand, PostDetailDto>,
    IRequestHandler<UpdatePostCommand, PostDetailDto>,
    IRequestHandler<TransformPostCommand, PostDetailDto>,
    IRequestHandler<SubmitForApprovalCommand, PostDetailDto>,
    IRequestHandler<GetPostsQuery, PagedResult<PostSummaryDto>>,
    IRequestHandler<GetPostByIdQuery, PostDetailDto>,
    IRequestHandler<ComparePostVersionsQuery, VersionComparisonDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAIClient _aiClient;
    private readonly IPromptInjectionGuard _guard;
    private readonly IAuditService _audit;
    private readonly IMediator _mediator;

    public ContentHandlers(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAIClient aiClient,
        IPromptInjectionGuard guard,
        IAuditService audit,
        IMediator mediator)
    {
        _db = db;
        _currentUser = currentUser;
        _aiClient = aiClient;
        _guard = guard;
        _audit = audit;
        _mediator = mediator;
    }

    public async Task<PostDetailDto> Handle(GeneratePostCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var profile = await _db.ProfessionalProfiles
            .Include(p => p.ProfileSkills).ThenInclude(ps => ps.Skill)
            .FirstOrDefaultAsync(p => p.UserId == userId && !p.IsDeleted, cancellationToken);

        var safeTopic = _guard.SanitizeUntrustedInput(request.TopicOrPrompt, 2500);
        var skillsList = profile is not null
            ? string.Join(", ", profile.ProfileSkills.Select(s => s.Skill.Name))
            : "C#, .NET 10, ASP.NET Core, Azure, Microservices, Angular, AI + .NET";

        var systemPrompt = await BuildSystemPromptAsync(userId, profile, skillsList, cancellationToken);
        var userPrompt = $@"Generate a LinkedIn post based on the request below.
Topic / Prompt: {safeTopic}
Content Type: {request.ContentType}
Format: {request.Format}
Target Audience: {request.TargetAudienceOverride ?? "Senior .NET Developers, Software Architects, Engineering Managers, Tech Recruiters"}
Reference Source URLs: {(request.SourceUrls is { Count: > 0 } ? string.Join(", ", request.SourceUrls) : "None provided")}

Rules:
- Natural professional English, human-like, practical, zero generic AI fluff.
- Never invent personal company achievements, fake client metrics, or unverified certifications.
- Include concrete technical code/architecture guidance in practicalExample.
- Return STRICT JSON matching:
{{
  ""title"": ""..."",
  ""openingHook"": ""..."",
  ""mainContent"": ""..."",
  ""practicalExample"": ""..."",
  ""callToAction"": ""..."",
  ""suggestedVisual"": ""..."",
  ""hashtags"": [""dotnet"", ""azure"", ""softwarearchitecture""],
  ""sourceUrls"": [],
  ""contentCategory"": ""..."",
  ""targetAudience"": ""..."",
  ""estimatedQualityScore"": 86
}}";

        var aiResult = await _aiClient.GenerateStructuredJsonAsync<GeneratedPostAIResponse>(
            "ContentGeneration", systemPrompt, userPrompt, 0.45, 2200, cancellationToken);

        LogUsage(userId, "ContentGeneration", aiResult.Usage);

        var post = new Post
        {
            UserId = userId,
            ContentPillarId = request.ContentPillarId,
            ContentIdeaId = request.ContentIdeaId,
            ResearchTopicId = request.ResearchTopicId,
            ContentType = request.ContentType,
            Format = request.Format,
            Status = PostStatus.Draft
        };

        var mergedSources = (request.SourceUrls ?? Array.Empty<string>())
            .Concat(aiResult.Data.SourceUrls ?? new List<string>())
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct()
            .ToList();

        var version = post.AddVersion(
            string.IsNullOrWhiteSpace(aiResult.Data.Title) ? safeTopic.Split('\n')[0] : aiResult.Data.Title,
            aiResult.Data.OpeningHook,
            aiResult.Data.MainContent,
            aiResult.Data.PracticalExample,
            aiResult.Data.CallToAction,
            aiResult.Data.SuggestedVisual,
            JsonSerializer.Serialize(mergedSources),
            string.IsNullOrWhiteSpace(aiResult.Data.TargetAudience) ? "Senior .NET Developers & Architects" : aiResult.Data.TargetAudience,
            userId,
            "Initial AI draft generated");

        _db.Posts.Add(post);
        await SyncHashtagsAsync(post, aiResult.Data.Hashtags, cancellationToken);

        if (request.ContentIdeaId.HasValue)
        {
            var idea = await _db.ContentIdeas.FirstOrDefaultAsync(i => i.Id == request.ContentIdeaId.Value && i.UserId == userId, cancellationToken);
            if (idea is not null) idea.Status = ContentIdeaStatus.DraftCreated;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "Post", post.Id.ToString(), "PostGenerated",
            new { post.ContentType, post.Format, version.VersionNumber }, cancellationToken);

        if (request.AutoRunReview)
        {
            await _mediator.Send(new Reviews.RunAIReviewCommand(post.Id, version.Id), cancellationToken);
        }

        return await Handle(new GetPostByIdQuery(post.Id), cancellationToken);
    }

    public async Task<PostDetailDto> Handle(UpdatePostCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await LoadPostWithDetailsAsync(request.PostId, userId, cancellationToken);

        var wasApproved = post.Status == PostStatus.Approved || post.Status == PostStatus.Scheduled;
        var newVersion = post.AddVersion(
            request.Title,
            request.OpeningHook,
            request.MainContent,
            request.PracticalExample,
            request.CallToAction,
            request.SuggestedVisual,
            JsonSerializer.Serialize(request.SourceUrls ?? Array.Empty<string>()),
            request.TargetAudience,
            userId,
            string.IsNullOrWhiteSpace(request.ChangeSummary) ? "Updated in Content Studio" : request.ChangeSummary);

        _db.PostVersions.Add(newVersion);
        await SyncHashtagsAsync(post, request.Hashtags, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(userId, "Post", post.Id.ToString(),
            wasApproved ? "PostEditedApprovalInvalidated" : "PostEdited",
            new { newVersion.VersionNumber, newVersion.ContentHash, WasApproved = wasApproved }, cancellationToken);

        return await Handle(new GetPostByIdQuery(post.Id), cancellationToken);
    }

    public async Task<PostDetailDto> Handle(TransformPostCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await LoadPostWithDetailsAsync(request.PostId, userId, cancellationToken);
        var current = post.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault()
            ?? throw new AppException("Post has no version to transform.", 400, "NO_VERSION");

        var instruction = request.Action switch
        {
            PostTransformAction.Regenerate => "Regenerate this LinkedIn post with a fresher structure while keeping technical facts accurate.",
            PostTransformAction.Expand => "Expand the technical depth and practical takeaways without adding fluff.",
            PostTransformAction.Shorten => "Make this concise and punchy under 180 words while preserving the core technical insight.",
            PostTransformAction.ImproveHook => "Rewrite ONLY to make the opening hook sharper and more compelling for senior engineers, preserving accuracy.",
            PostTransformAction.ChangeTone => $"Rewrite in this tone: {request.TargetTone ?? "Direct, architectural, senior engineering peer tone"}.",
            PostTransformAction.CorrectGrammar => "Correct grammar, punctuation, and flow without changing technical meaning.",
            PostTransformAction.AddExamples => "Strengthen the practicalExample section with a concrete, realistic .NET/Azure engineering example.",
            PostTransformAction.SimplifyTechnical => "Explain the technical concept clearly for broader engineering & recruiter readability without losing precision.",
            _ => "Improve clarity."
        };

        var safeCustom = _guard.SanitizeUntrustedInput(request.CustomInstruction ?? string.Empty, 500);
        var userPrompt = $@"Transform the following LinkedIn post.
Action: {instruction}
Additional Note: {safeCustom}

Current Version:
Title: {current.Title}
OpeningHook: {current.OpeningHook}
MainContent: {current.MainContent}
PracticalExample: {current.PracticalExample}
CallToAction: {current.CallToAction}
TargetAudience: {current.TargetAudience}

Return STRICT JSON with the exact schema:
{{ ""title"": ""..."", ""openingHook"": ""..."", ""mainContent"": ""..."", ""practicalExample"": ""..."", ""callToAction"": ""..."", ""suggestedVisual"": ""..."", ""hashtags"": [""...""], ""sourceUrls"": [], ""contentCategory"": ""..."", ""targetAudience"": ""..."", ""estimatedQualityScore"": 85 }}";

        var aiResult = await _aiClient.GenerateStructuredJsonAsync<GeneratedPostAIResponse>(
            $"PostTransform_{request.Action}",
            "You are a senior .NET technical editor. Never invent personal experiences, metrics, or unverified facts. Return strict JSON.",
            userPrompt, 0.4, 2000, cancellationToken);

        LogUsage(userId, $"PostTransform_{request.Action}", aiResult.Usage);

        var newVer = post.AddVersion(
            string.IsNullOrWhiteSpace(aiResult.Data.Title) ? current.Title : aiResult.Data.Title,
            string.IsNullOrWhiteSpace(aiResult.Data.OpeningHook) ? current.OpeningHook : aiResult.Data.OpeningHook,
            string.IsNullOrWhiteSpace(aiResult.Data.MainContent) ? current.MainContent : aiResult.Data.MainContent,
            string.IsNullOrWhiteSpace(aiResult.Data.PracticalExample) ? current.PracticalExample : aiResult.Data.PracticalExample,
            string.IsNullOrWhiteSpace(aiResult.Data.CallToAction) ? current.CallToAction : aiResult.Data.CallToAction,
            string.IsNullOrWhiteSpace(aiResult.Data.SuggestedVisual) ? current.SuggestedVisual : aiResult.Data.SuggestedVisual,
            current.SourceUrlsJson,
            string.IsNullOrWhiteSpace(aiResult.Data.TargetAudience) ? current.TargetAudience : aiResult.Data.TargetAudience,
            userId,
            $"AI Transform: {request.Action}");

        _db.PostVersions.Add(newVer);
        if (aiResult.Data.Hashtags.Count > 0)
            await SyncHashtagsAsync(post, aiResult.Data.Hashtags, cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "Post", post.Id.ToString(), "PostTransformed",
            new { Action = request.Action.ToString(), newVer.VersionNumber }, cancellationToken);

        return await Handle(new GetPostByIdQuery(post.Id), cancellationToken);
    }

    public async Task<PostDetailDto> Handle(SubmitForApprovalCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await LoadPostWithDetailsAsync(request.PostId, userId, cancellationToken);
        post.SubmitForApproval();
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "Post", post.Id.ToString(), "SubmittedForApproval", new { post.CurrentVersionNumber }, cancellationToken);
        return await Handle(new GetPostByIdQuery(post.Id), cancellationToken);
    }

    public async Task<PagedResult<PostSummaryDto>> Handle(GetPostsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var query = _db.Posts
            .Include(p => p.ContentPillar)
            .Include(p => p.Versions)
            .Include(p => p.AIReviews)
            .Include(p => p.PostHashtags).ThenInclude(ph => ph.Hashtag)
            .Where(p => p.UserId == userId && !p.IsDeleted);

        if (request.Status.HasValue)
            query = query.Where(p => p.Status == request.Status.Value);
        if (request.PillarId.HasValue)
            query = query.Where(p => p.ContentPillarId == request.PillarId.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(p => p.Versions.Any(v => v.Title.Contains(term) || v.MainContent.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var posts = await query
            .OrderByDescending(p => p.UpdatedAtUtc)
            .Skip((Math.Max(1, request.Page) - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var items = posts.Select(p =>
        {
            var latestVer = p.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
            var latestReview = latestVer is null ? null : p.AIReviews.Where(r => r.PostVersionId == latestVer.Id).OrderByDescending(r => r.ReviewedAtUtc).FirstOrDefault();
            return new PostSummaryDto(
                p.Id,
                p.ContentPillarId,
                p.ContentPillar?.Name,
                p.ContentType,
                p.Format,
                p.Status,
                p.CurrentVersionNumber,
                p.ApprovedVersionId,
                p.ScheduledForUtc,
                latestVer?.Title ?? "Untitled Draft",
                latestVer?.OpeningHook ?? string.Empty,
                latestReview?.OverallScore,
                latestReview?.PassedThreshold,
                p.PostHashtags.OrderBy(h => h.DisplayOrder).Select(h => h.Hashtag.Tag).ToList(),
                p.UpdatedAtUtc);
        }).ToList();

        return new PagedResult<PostSummaryDto> { Items = items, Page = request.Page, PageSize = request.PageSize, TotalCount = total };
    }

    public async Task<PostDetailDto> Handle(GetPostByIdQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await LoadPostWithDetailsAsync(request.PostId, userId, cancellationToken);
        var tags = post.PostHashtags.OrderBy(h => h.DisplayOrder).Select(h => h.Hashtag.Tag).ToList();

        var versionDtos = post.Versions
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => MapVersion(v, tags))
            .ToList();

        var reviewDtos = post.AIReviews
            .OrderByDescending(r => r.ReviewedAtUtc)
            .Select(Reviews.ReviewMapper.Map)
            .ToList();

        var assetDtos = post.MediaAssets
            .Where(m => !m.IsDeleted)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Select(Visuals.VisualMapper.Map)
            .ToList();

        return new PostDetailDto(
            post.Id,
            post.ContentPillarId,
            post.ContentPillar?.Name,
            post.ContentIdeaId,
            post.ResearchTopicId,
            post.ContentType,
            post.Format,
            post.Status,
            post.CurrentVersionNumber,
            post.ApprovedVersionId,
            post.HasValidActiveApproval(),
            post.ScheduledForUtc,
            tags,
            versionDtos.FirstOrDefault(),
            versionDtos,
            reviewDtos,
            assetDtos,
            post.CreatedAtUtc,
            post.UpdatedAtUtc);
    }

    public async Task<VersionComparisonDto> Handle(ComparePostVersionsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await LoadPostWithDetailsAsync(request.PostId, userId, cancellationToken);
        var tags = post.PostHashtags.OrderBy(h => h.DisplayOrder).Select(h => h.Hashtag.Tag).ToList();

        var left = post.Versions.FirstOrDefault(v => v.VersionNumber == request.LeftVersionNumber)
            ?? throw new AppException($"Version {request.LeftVersionNumber} not found.", 404, "VERSION_NOT_FOUND");
        var right = post.Versions.FirstOrDefault(v => v.VersionNumber == request.RightVersionNumber)
            ?? throw new AppException($"Version {request.RightVersionNumber} not found.", 404, "VERSION_NOT_FOUND");

        return new VersionComparisonDto(
            MapVersion(left, tags),
            MapVersion(right, tags),
            left.Title != right.Title,
            left.OpeningHook != right.OpeningHook,
            left.MainContent != right.MainContent,
            left.PracticalExample != right.PracticalExample,
            left.CallToAction != right.CallToAction);
    }

    private async Task<Post> LoadPostWithDetailsAsync(Guid postId, Guid userId, CancellationToken ct) =>
        await _db.Posts
            .Include(p => p.ContentPillar)
            .Include(p => p.Versions)
            .Include(p => p.AIReviews)
            .Include(p => p.Approvals)
            .Include(p => p.MediaAssets)
            .Include(p => p.PostHashtags).ThenInclude(ph => ph.Hashtag)
            .FirstOrDefaultAsync(p => p.Id == postId && p.UserId == userId && !p.IsDeleted, ct)
            ?? throw new AppException("Post not found.", 404, "NOT_FOUND");

    private async Task<string> BuildSystemPromptAsync(Guid userId, ProfessionalProfile? profile, string skills, CancellationToken ct)
    {
        var template = await _db.PromptTemplates
            .FirstOrDefaultAsync(t => t.Key == "linkedin-post-generator" && t.IsActive && (t.UserId == userId || t.UserId == null), ct);

        var baseSystem = template?.SystemPrompt ??
            "You are a personal technical branding assistant for a Senior Full Stack .NET Developer & Technical Lead (9-10 years experience) specializing in .NET 10, Azure, Microservices, Angular, System Design, and AI + .NET.";

        if (profile is null) return baseSystem;

        return $"{baseSystem}\nAuthor Context: {profile.FullName}, {profile.CurrentDesignation}, {profile.YearsOfExperience} yrs exp.\nSkills: {skills}\nCareer Direction: {profile.CareerGoals}\nPreferred Tone: {profile.PreferredWritingTone}";
    }

    private async Task SyncHashtagsAsync(Post post, IEnumerable<string>? tags, CancellationToken ct)
    {
        if (tags is null) return;
        var cleanTags = tags
            .Select(t => t.Trim().TrimStart('#'))
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

        var existingLinks = await _db.PostHashtags.Where(ph => ph.PostId == post.Id).ToListAsync(ct);
        _db.PostHashtags.RemoveRange(existingLinks);
        post.PostHashtags.Clear();

        var allTags = await _db.Hashtags.ToListAsync(ct);
        int order = 1;
        foreach (var raw in cleanTags)
        {
            var norm = raw.ToLowerInvariant();
            var tagEntity = allTags.FirstOrDefault(h => h.NormalizedTag == norm);
            if (tagEntity is null)
            {
                tagEntity = new Hashtag { Tag = $"#{raw}", NormalizedTag = norm, Category = "Tech", UsageCount = 1 };
                _db.Hashtags.Add(tagEntity);
                allTags.Add(tagEntity);
            }
            else
            {
                tagEntity.UsageCount += 1;
            }

            post.PostHashtags.Add(new PostHashtag
            {
                Post = post,
                Hashtag = tagEntity,
                DisplayOrder = order++
            });
        }
    }

    private void LogUsage(Guid userId, string op, AIUsageMetadata usage) =>
        _db.AIUsageLogs.Add(new AIUsageLog
        {
            UserId = userId,
            OperationType = op,
            Provider = usage.Provider,
            DeploymentName = usage.DeploymentName,
            PromptTokens = usage.PromptTokens,
            CompletionTokens = usage.CompletionTokens,
            TotalTokens = usage.TotalTokens,
            EstimatedCostUsd = usage.EstimatedCostUsd,
            DurationMs = usage.DurationMs,
            Success = true,
            CorrelationId = _currentUser.CorrelationId
        });

    private static PostVersionDto MapVersion(PostVersion v, IReadOnlyList<string> tags)
    {
        var urls = JsonSerializer.Deserialize<List<string>>(v.SourceUrlsJson) ?? new List<string>();
        return new PostVersionDto(
            v.Id, v.VersionNumber, v.Title, v.OpeningHook, v.MainContent, v.PracticalExample,
            v.CallToAction, v.SuggestedVisual, urls, v.TargetAudience, v.ContentHash,
            v.ChangeSummary, v.FormatForLinkedIn(tags), v.CreatedAtUtc);
    }
}
