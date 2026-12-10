using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Features.Publishing;

public record PublishingJobDto(
    Guid Id,
    Guid PostId,
    string PostTitle,
    Guid PostVersionId,
    string IdempotencyKey,
    PublishMode PublishMode,
    DateTime ScheduledForUtc,
    PublishingJobStatus Status,
    string? HangfireJobId,
    int AttemptCount,
    string? LastError,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc);

public record PublishedPostDto(
    Guid Id,
    Guid PostId,
    string PostTitle,
    Guid PostVersionId,
    string? ExternalLinkedInPostId,
    string? ExternalPostUrl,
    PublishMode PublishMode,
    DateTime PublishedAtUtc,
    bool ConfirmedByUser);

public record SchedulePostCommand(Guid PostId, DateTime ScheduledForUtc, PublishMode Mode = PublishMode.LinkedInApi)
    : IRequest<PublishingJobDto>;

public record PublishPostNowCommand(Guid PostId, PublishMode Mode = PublishMode.LinkedInApi, string? IdempotencyKey = null)
    : IRequest<PublishingJobDto>;

public record RecordManualPublishCommand(Guid PostId, string ExternalPostUrl, string? ExternalLinkedInPostId = null)
    : IRequest<PublishedPostDto>;

public record ReconcileOutcomeUnknownCommand(Guid PublishingJobId, bool DidPublishSucceed, string? ExternalPostUrl, string? ExternalLinkedInPostId, string? Notes)
    : IRequest<PublishingJobDto>;

public record CancelScheduledJobCommand(Guid PublishingJobId) : IRequest<bool>;
public record GetPublishingQueueQuery : IRequest<IReadOnlyList<PublishingJobDto>>;
public record GetPublishingHistoryQuery : IRequest<IReadOnlyList<PublishedPostDto>>;

public class PublishingHandlers :
    IRequestHandler<SchedulePostCommand, PublishingJobDto>,
    IRequestHandler<PublishPostNowCommand, PublishingJobDto>,
    IRequestHandler<RecordManualPublishCommand, PublishedPostDto>,
    IRequestHandler<ReconcileOutcomeUnknownCommand, PublishingJobDto>,
    IRequestHandler<CancelScheduledJobCommand, bool>,
    IRequestHandler<GetPublishingQueueQuery, IReadOnlyList<PublishingJobDto>>,
    IRequestHandler<GetPublishingHistoryQuery, IReadOnlyList<PublishedPostDto>>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IJobScheduler _scheduler;
    private readonly IPublishingExecutor _executor;
    private readonly IAuditService _audit;

    public PublishingHandlers(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IJobScheduler scheduler,
        IPublishingExecutor executor,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _scheduler = scheduler;
        _executor = executor;
        _audit = audit;
    }

    public async Task<PublishingJobDto> Handle(SchedulePostCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await LoadApprovedPostAsync(request.PostId, userId, cancellationToken);

        var approvedVersion = post.Versions.First(v => v.Id == post.ApprovedVersionId!.Value);
        var activeApproval = post.Approvals.First(a => a.PostVersionId == approvedVersion.Id && a.IsActive && a.Action == ApprovalAction.Approved);

        var scheduledUtc = DateTime.SpecifyKind(request.ScheduledForUtc, DateTimeKind.Utc);
        if (scheduledUtc < DateTime.UtcNow.AddMinutes(-1))
            throw new AppException("Scheduled time must be in the future.", 400, "INVALID_SCHEDULE_TIME");

        post.Schedule(scheduledUtc);

        var idempotencyKey = $"sched-{post.Id:N}-{approvedVersion.ContentHash[..12]}-{scheduledUtc:yyyyMMddHHmm}";
        var existingJob = await _db.PublishingJobs.FirstOrDefaultAsync(j => j.IdempotencyKey == idempotencyKey, cancellationToken);
        if (existingJob is not null)
            return MapJob(existingJob, approvedVersion.Title);

        var job = new PublishingJob
        {
            PostId = post.Id,
            PostVersionId = approvedVersion.Id,
            ApprovalId = activeApproval.Id,
            IdempotencyKey = idempotencyKey,
            PublishMode = request.Mode,
            ScheduledForUtc = scheduledUtc,
            Status = PublishingJobStatus.Queued
        };

        _db.PublishingJobs.Add(job);
        await _db.SaveChangesAsync(cancellationToken);

        job.HangfireJobId = _scheduler.SchedulePost(job.Id, new DateTimeOffset(scheduledUtc, TimeSpan.Zero));
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(userId, "PublishingJob", job.Id.ToString(), "PostScheduled",
            new { post.Id, scheduledUtc, job.IdempotencyKey }, cancellationToken);

        return MapJob(job, approvedVersion.Title);
    }

    public async Task<PublishingJobDto> Handle(PublishPostNowCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await LoadApprovedPostAsync(request.PostId, userId, cancellationToken);

        var approvedVersion = post.Versions.First(v => v.Id == post.ApprovedVersionId!.Value);
        var activeApproval = post.Approvals.First(a => a.PostVersionId == approvedVersion.Id && a.IsActive && a.Action == ApprovalAction.Approved);

        var idempotencyKey = !string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? request.IdempotencyKey.Trim()
            : $"pub-{post.Id:N}-{approvedVersion.ContentHash[..16]}";

        var existingJob = await _db.PublishingJobs.FirstOrDefaultAsync(j => j.IdempotencyKey == idempotencyKey, cancellationToken);
        if (existingJob is not null)
            return MapJob(existingJob, approvedVersion.Title);

        var hasUncertain = await _db.PublishingJobs.AnyAsync(j =>
            j.PostId == post.Id && j.Status == PublishingJobStatus.OutcomeUnknown, cancellationToken);
        if (hasUncertain)
            throw new AppException("Previous publishing attempt has OutcomeUnknown. Reconcile outcome before retrying.", 409, "RECONCILIATION_REQUIRED");

        var job = new PublishingJob
        {
            PostId = post.Id,
            PostVersionId = approvedVersion.Id,
            ApprovalId = activeApproval.Id,
            IdempotencyKey = idempotencyKey,
            PublishMode = request.Mode,
            ScheduledForUtc = DateTime.UtcNow,
            Status = PublishingJobStatus.Queued
        };

        _db.PublishingJobs.Add(job);
        await _db.SaveChangesAsync(cancellationToken);

        await _executor.ExecutePublishingJobAsync(job.Id, cancellationToken);

        var refreshed = await _db.PublishingJobs.FirstAsync(j => j.Id == job.Id, cancellationToken);
        return MapJob(refreshed, approvedVersion.Title);
    }

    public async Task<PublishedPostDto> Handle(RecordManualPublishCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await LoadApprovedPostAsync(request.PostId, userId, cancellationToken);
        var approvedVersion = post.Versions.First(v => v.Id == post.ApprovedVersionId!.Value);
        var activeApproval = post.Approvals.First(a => a.PostVersionId == approvedVersion.Id && a.IsActive && a.Action == ApprovalAction.Approved);

        post.MarkPublishing();
        var job = new PublishingJob
        {
            PostId = post.Id,
            PostVersionId = approvedVersion.Id,
            ApprovalId = activeApproval.Id,
            IdempotencyKey = $"manual-{post.Id:N}-{approvedVersion.ContentHash[..12]}",
            PublishMode = PublishMode.Manual,
            ScheduledForUtc = DateTime.UtcNow,
            Status = PublishingJobStatus.Succeeded,
            AttemptCount = 1,
            StartedAtUtc = DateTime.UtcNow,
            CompletedAtUtc = DateTime.UtcNow
        };
        _db.PublishingJobs.Add(job);

        var published = new PublishedPost
        {
            PostId = post.Id,
            PostVersionId = approvedVersion.Id,
            PublishingJobId = job.Id,
            ExternalLinkedInPostId = string.IsNullOrWhiteSpace(request.ExternalLinkedInPostId) ? null : request.ExternalLinkedInPostId.Trim(),
            ExternalPostUrl = request.ExternalPostUrl.Trim(),
            PublishMode = PublishMode.Manual,
            PublishedAtUtc = DateTime.UtcNow,
            ConfirmedByUser = true
        };
        _db.PublishedPosts.Add(published);

        post.MarkPublished();
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(userId, "PublishedPost", published.Id.ToString(), "ManualPublishRecorded",
            new { post.Id, published.ExternalPostUrl }, cancellationToken);

        return new PublishedPostDto(
            published.Id, post.Id, approvedVersion.Title, approvedVersion.Id,
            published.ExternalLinkedInPostId, published.ExternalPostUrl, published.PublishMode,
            published.PublishedAtUtc, published.ConfirmedByUser);
    }

    public async Task<PublishingJobDto> Handle(ReconcileOutcomeUnknownCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var job = await _db.PublishingJobs
            .Include(j => j.Post).ThenInclude(p => p.Versions)
            .FirstOrDefaultAsync(j => j.Id == request.PublishingJobId && j.Post.UserId == userId, cancellationToken)
            ?? throw new AppException("Publishing job not found.", 404, "NOT_FOUND");

        if (job.Status != PublishingJobStatus.OutcomeUnknown)
            throw new AppException("Only OutcomeUnknown jobs can be reconciled.", 400, "INVALID_STATUS");

        var ver = job.Post.Versions.First(v => v.Id == job.PostVersionId);

        if (request.DidPublishSucceed)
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
                ExternalLinkedInPostId = request.ExternalLinkedInPostId,
                ExternalPostUrl = request.ExternalPostUrl,
                PublishMode = job.PublishMode,
                PublishedAtUtc = DateTime.UtcNow,
                ConfirmedByUser = true
            });
        }
        else
        {
            job.Status = PublishingJobStatus.Failed;
            job.CompletedAtUtc = DateTime.UtcNow;
            job.LastError = request.Notes ?? "Reconciled as not published on LinkedIn.";
            job.Post.MarkFailed();
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "PublishingJob", job.Id.ToString(), "OutcomeReconciled",
            new { request.DidPublishSucceed, request.ExternalPostUrl }, cancellationToken);

        return MapJob(job, ver.Title);
    }

    public async Task<bool> Handle(CancelScheduledJobCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var job = await _db.PublishingJobs
            .Include(j => j.Post).ThenInclude(p => p.Approvals)
            .Include(j => j.Post).ThenInclude(p => p.Versions)
            .FirstOrDefaultAsync(j => j.Id == request.PublishingJobId && j.Post.UserId == userId, cancellationToken)
            ?? throw new AppException("Publishing job not found.", 404, "NOT_FOUND");

        if (job.Status != PublishingJobStatus.Queued)
            throw new AppException("Only queued jobs can be cancelled.", 400, "INVALID_STATUS");

        _scheduler.CancelScheduledJob(job.HangfireJobId);
        job.Status = PublishingJobStatus.Cancelled;
        job.CompletedAtUtc = DateTime.UtcNow;

        if (job.Post.Status == PostStatus.Scheduled && job.Post.HasValidActiveApproval())
        {
            job.Post.Status = PostStatus.Approved;
            job.Post.ScheduledForUtc = null;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<PublishingJobDto>> Handle(GetPublishingQueueQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var jobs = await _db.PublishingJobs
            .Include(j => j.Post).ThenInclude(p => p.Versions)
            .Where(j => j.Post.UserId == userId)
            .OrderByDescending(j => j.ScheduledForUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        return jobs.Select(j =>
        {
            var title = j.Post.Versions.FirstOrDefault(v => v.Id == j.PostVersionId)?.Title ?? "Untitled";
            return MapJob(j, title);
        }).ToList();
    }

    public async Task<IReadOnlyList<PublishedPostDto>> Handle(GetPublishingHistoryQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var items = await _db.PublishedPosts
            .Include(pp => pp.Post).ThenInclude(p => p.Versions)
            .Where(pp => pp.Post.UserId == userId)
            .OrderByDescending(pp => pp.PublishedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        return items.Select(pp =>
        {
            var title = pp.Post.Versions.FirstOrDefault(v => v.Id == pp.PostVersionId)?.Title ?? "Untitled";
            return new PublishedPostDto(
                pp.Id, pp.PostId, title, pp.PostVersionId,
                pp.ExternalLinkedInPostId, pp.ExternalPostUrl, pp.PublishMode,
                pp.PublishedAtUtc, pp.ConfirmedByUser);
        }).ToList();
    }

    private async Task<Post> LoadApprovedPostAsync(Guid postId, Guid userId, CancellationToken ct)
    {
        var post = await _db.Posts
            .Include(p => p.Versions)
            .Include(p => p.Approvals)
            .FirstOrDefaultAsync(p => p.Id == postId && p.UserId == userId && !p.IsDeleted, ct)
            ?? throw new AppException("Post not found.", 404, "NOT_FOUND");

        if (!post.HasValidActiveApproval())
            throw new AppException("Explicit human approval for the current version is required before publishing or scheduling.", 403, "APPROVAL_REQUIRED");

        return post;
    }

    private static PublishingJobDto MapJob(PublishingJob j, string title) => new(
        j.Id, j.PostId, title, j.PostVersionId, j.IdempotencyKey, j.PublishMode,
        j.ScheduledForUtc, j.Status, j.HangfireJobId, j.AttemptCount, j.LastError,
        j.StartedAtUtc, j.CompletedAtUtc);
}
