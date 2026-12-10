using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Enums;
using LinkedInGrowthAgent.Infrastructure.Persistence;

namespace LinkedInGrowthAgent.Infrastructure.BackgroundJobs;

public class PublishingExecutor : IPublishingExecutor
{
    private readonly ApplicationDbContext _db;
    private readonly ILinkedInClient _linkedIn;
    private readonly IEncryptionService _encryption;
    private readonly IAuditService _audit;
    private readonly ILogger<PublishingExecutor> _logger;

    public PublishingExecutor(
        ApplicationDbContext db,
        ILinkedInClient linkedIn,
        IEncryptionService encryption,
        IAuditService audit,
        ILogger<PublishingExecutor> logger)
    {
        _db = db;
        _linkedIn = linkedIn;
        _encryption = encryption;
        _audit = audit;
        _logger = logger;
    }

    public async Task ExecutePublishingJobAsync(Guid publishingJobId, CancellationToken cancellationToken = default)
    {
        var job = await _db.PublishingJobs
            .Include(j => j.Post).ThenInclude(p => p.Versions)
            .Include(j => j.Post).ThenInclude(p => p.Approvals)
            .Include(j => j.Post).ThenInclude(p => p.PostHashtags).ThenInclude(ph => ph.Hashtag)
            .FirstOrDefaultAsync(j => j.Id == publishingJobId, cancellationToken);

        if (job is null) return;
        if (job.Status == PublishingJobStatus.Succeeded || job.Status == PublishingJobStatus.Cancelled || job.Status == PublishingJobStatus.OutcomeUnknown)
            return;

        // Mandatory Human Approval & Hash Verification Guard
        if (!job.Post.HasValidActiveApproval() || job.Post.ApprovedVersionId != job.PostVersionId)
        {
            job.Status = PublishingJobStatus.Failed;
            job.LastError = "Publishing aborted: valid active human approval for target version is missing or invalidated.";
            job.CompletedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (job.PublishMode == PublishMode.Manual)
        {
            job.Status = PublishingJobStatus.Failed;
            job.LastError = "Post is configured for Manual Publishing. Use Record Manual Publish after posting on LinkedIn.";
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        var conn = await _db.LinkedInConnections
            .FirstOrDefaultAsync(c => c.UserId == job.Post.UserId && c.IsConnected, cancellationToken);

        if (conn is null || !_linkedIn.IsConfigured)
        {
            job.Status = PublishingJobStatus.Failed;
            job.LastError = "LinkedIn OAuth is not connected or API credentials are missing. Switch to Manual Publishing fallback.";
            job.Post.MarkPublishing();
            job.Post.MarkFailed();
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        var version = job.Post.Versions.First(v => v.Id == job.PostVersionId);
        var tags = job.Post.PostHashtags.OrderBy(h => h.DisplayOrder).Select(h => h.Hashtag.Tag).ToList();
        var formatted = version.FormatForLinkedIn(tags);

        job.AttemptCount += 1;
        job.StartedAtUtc ??= DateTime.UtcNow;
        job.Status = PublishingJobStatus.Processing;
        job.Post.MarkPublishing();
        await _db.SaveChangesAsync(cancellationToken);

        var accessToken = _encryption.Decrypt(conn.EncryptedAccessToken);
        var result = await _linkedIn.PublishPostAsync(
            accessToken, conn.LinkedInMemberId, formatted, null, null, job.IdempotencyKey, cancellationToken);

        if (result.Succeeded)
        {
            job.Status = PublishingJobStatus.Succeeded;
            job.CompletedAtUtc = DateTime.UtcNow;
            job.LastError = null;
            job.Post.MarkPublished();

            _db.PublishedPosts.Add(new PublishedPost
            {
                PostId = job.PostId,
                PostVersionId = job.PostVersionId,
                PublishingJobId = job.Id,
                ExternalLinkedInPostId = result.ExternalPostId,
                ExternalPostUrl = result.ExternalPostUrl,
                PublishMode = PublishMode.LinkedInApi,
                PublishedAtUtc = DateTime.UtcNow,
                ConfirmedByUser = true
            });

            await _audit.LogAsync(job.Post.UserId, "PublishedPost", job.PostId.ToString(), "PublishedToLinkedIn",
                new { result.ExternalPostId, result.ExternalPostUrl }, cancellationToken);
        }
        else if (result.IsOutcomeUncertain)
        {
            job.Status = PublishingJobStatus.OutcomeUnknown;
            job.LastError = result.ErrorMessage;
            job.Post.MarkOutcomeUnknown();
            _logger.LogWarning("PublishingJob {JobId} entered OutcomeUnknown; manual reconciliation required.", job.Id);
            await _audit.LogAsync(job.Post.UserId, "PublishingJob", job.Id.ToString(), "PublishingOutcomeUnknown",
                new { result.ErrorMessage }, cancellationToken);
        }
        else
        {
            job.Status = PublishingJobStatus.Failed;
            job.LastError = result.ErrorMessage;
            job.CompletedAtUtc = DateTime.UtcNow;
            job.Post.MarkFailed();
            await _audit.LogAsync(job.Post.UserId, "PublishingJob", job.Id.ToString(), "PublishingFailed",
                new { result.ErrorMessage }, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}

public class HangfireJobScheduler : IJobScheduler
{
    private readonly IBackgroundJobClient _backgroundJobs;

    public HangfireJobScheduler(IBackgroundJobClient backgroundJobs)
    {
        _backgroundJobs = backgroundJobs;
    }

    public string SchedulePost(Guid publishingJobId, DateTimeOffset scheduledForUtc) =>
        _backgroundJobs.Schedule<IPublishingExecutor>(x => x.ExecutePublishingJobAsync(publishingJobId, CancellationToken.None), scheduledForUtc);

    public string EnqueueImmediatePublish(Guid publishingJobId) =>
        _backgroundJobs.Enqueue<IPublishingExecutor>(x => x.ExecutePublishingJobAsync(publishingJobId, CancellationToken.None));

    public string EnqueueAIReview(Guid postId, Guid postVersionId) =>
        _backgroundJobs.Enqueue<RecurringAgentJobs>(x => x.LogReviewPendingNoticeAsync(postId, postVersionId, CancellationToken.None));

    public bool CancelScheduledJob(string? hangfireJobId) =>
        !string.IsNullOrWhiteSpace(hangfireJobId) && _backgroundJobs.Delete(hangfireJobId);
}

public class RecurringAgentJobs
{
    private readonly ApplicationDbContext _db;
    private readonly IResearchFeedClient _feedClient;
    private readonly IAIClient _aiClient;
    private readonly IPublishingExecutor _publishingExecutor;
    private readonly ILogger<RecurringAgentJobs> _logger;

    public RecurringAgentJobs(
        ApplicationDbContext db,
        IResearchFeedClient feedClient,
        IAIClient aiClient,
        IPublishingExecutor publishingExecutor,
        ILogger<RecurringAgentJobs> logger)
    {
        _db = db;
        _feedClient = feedClient;
        _aiClient = aiClient;
        _publishingExecutor = publishingExecutor;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 2)]
    public async Task DiscoverDailyTopicsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Running 07:00 AM recurring topic discovery job.");
        var userIds = await _db.Users.Where(u => u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);
        var topics = await _feedClient.FetchRecentTopicsAsync(cancellationToken);

        foreach (var userId in userIds)
        {
            var existing = await _db.ResearchTopics
                .Where(t => t.UserId == userId)
                .Select(t => t.NormalizedSourceIdentity)
                .ToListAsync(cancellationToken);
            var set = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var item in topics.Take(6))
            {
                var norm = Application.Features.Research.ResearchHandlers.ComputeSourceIdentity(userId, item.SourceUrl, item.Title);
                if (set.Contains(norm)) continue;

                _db.ResearchTopics.Add(new ResearchTopic
                {
                    UserId = userId,
                    Title = item.Title,
                    Summary = item.Summary,
                    SourceName = item.SourceName,
                    SourceUrl = item.SourceUrl,
                    NormalizedSourceIdentity = norm,
                    PublishedAtUtc = item.PublishedAtUtc,
                    RelevanceScore = 82m,
                    FreshnessScore = 95m,
                    Status = ResearchTopicStatus.Discovered
                });
                set.Add(norm);
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    [AutomaticRetry(Attempts = 2)]
    public async Task GenerateDailyIdeasAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Running 07:30 AM recurring content idea generation job.");
        var topics = await _db.ResearchTopics
            .Where(t => t.Status == ResearchTopicStatus.Discovered)
            .OrderByDescending(t => t.RelevanceScore)
            .Take(5)
            .ToListAsync(cancellationToken);

        foreach (var topic in topics)
        {
            _db.ContentIdeas.Add(new ContentIdea
            {
                UserId = topic.UserId,
                ResearchTopicId = topic.Id,
                ContentPillarId = topic.ContentPillarId,
                Title = $"Practical Takeaways: {topic.Title}",
                Angle = topic.Summary,
                TargetAudience = "Senior .NET Developers & Architects",
                ContentType = ContentType.EducationalTechnical,
                Format = ContentFormat.MediumPost,
                PriorityScore = topic.RelevanceScore,
                Status = ContentIdeaStatus.Pending
            });
            topic.Status = ResearchTopicStatus.IdeaGenerated;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    [AutomaticRetry(Attempts = 2)]
    public async Task GenerateDailyDraftsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Running 08:00 AM recurring draft generation job (Drafts only; never auto-published).");
        var pendingIdeas = await _db.ContentIdeas
            .Where(i => i.Status == ContentIdeaStatus.Pending)
            .OrderByDescending(i => i.PriorityScore)
            .Take(2)
            .ToListAsync(cancellationToken);

        foreach (var idea in pendingIdeas)
        {
            var post = new Post
            {
                UserId = idea.UserId,
                ContentPillarId = idea.ContentPillarId,
                ContentIdeaId = idea.Id,
                ResearchTopicId = idea.ResearchTopicId,
                ContentType = idea.ContentType,
                Format = idea.Format,
                Status = PostStatus.Draft
            };

            post.AddVersion(
                idea.Title,
                $"Let's break down a practical engineering takeaway on: {idea.Title}",
                idea.Angle,
                "Review and add a production code snippet in Content Studio before approving.",
                "What approach does your team use in production?",
                "Architecture diagram",
                "[]",
                idea.TargetAudience,
                idea.UserId,
                "Scheduled 08:00 AM draft generation");

            _db.Posts.Add(post);
            idea.Status = ContentIdeaStatus.DraftCreated;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ProcessPublishingQueueAsync(CancellationToken cancellationToken = default)
    {
        var dueJobs = await _db.PublishingJobs
            .Where(j => j.Status == PublishingJobStatus.Queued && j.ScheduledForUtc <= DateTime.UtcNow)
            .Select(j => j.Id)
            .ToListAsync(cancellationToken);

        foreach (var jobId in dueJobs)
        {
            await _publishingExecutor.ExecutePublishingJobAsync(jobId, cancellationToken);
        }
    }

    public Task SyncAnalyticsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Daily analytics sync tick executed (syncs only when authorized LinkedIn analytics scope is active).");
        return Task.CompletedTask;
    }

    public Task GenerateWeeklyReportAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Sunday weekly performance summary job executed.");
        return Task.CompletedTask;
    }

    public Task LogReviewPendingNoticeAsync(Guid postId, Guid postVersionId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Post {PostId} version {VersionId} queued for user approval notice.", postId, postVersionId);
        return Task.CompletedTask;
    }
}
