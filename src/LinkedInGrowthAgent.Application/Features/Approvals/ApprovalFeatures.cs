using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Features.Approvals;

public record PendingApprovalItemDto(
    Guid PostId,
    Guid PostVersionId,
    int VersionNumber,
    string Title,
    string OpeningHook,
    string MainContent,
    string PracticalExample,
    string CallToAction,
    string ContentHash,
    PostStatus Status,
    decimal? LatestReviewScore,
    bool? PassedThreshold,
    bool RequiresHumanVerification,
    IReadOnlyList<string> Hashtags,
    DateTime UpdatedAtUtc);

public record ApprovalDecisionResultDto(
    Guid ApprovalId,
    Guid PostId,
    Guid PostVersionId,
    string ApprovedContentHash,
    ApprovalAction Action,
    PostStatus NewPostStatus,
    DateTime DecisionAtUtc);

public record GetPendingApprovalsQuery : IRequest<IReadOnlyList<PendingApprovalItemDto>>;
public record ApprovePostCommand(Guid PostId, Guid? PostVersionId = null, string? Comments = null) : IRequest<ApprovalDecisionResultDto>;
public record RejectPostCommand(Guid PostId, string Reason, bool RequestModification = false) : IRequest<ApprovalDecisionResultDto>;

public class RejectPostCommandValidator : AbstractValidator<RejectPostCommand>
{
    public RejectPostCommandValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

public class ApprovalHandlers :
    IRequestHandler<GetPendingApprovalsQuery, IReadOnlyList<PendingApprovalItemDto>>,
    IRequestHandler<ApprovePostCommand, ApprovalDecisionResultDto>,
    IRequestHandler<RejectPostCommand, ApprovalDecisionResultDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public ApprovalHandlers(IApplicationDbContext db, ICurrentUserService currentUser, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<IReadOnlyList<PendingApprovalItemDto>> Handle(GetPendingApprovalsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var posts = await _db.Posts
            .Include(p => p.Versions)
            .Include(p => p.AIReviews)
            .Include(p => p.PostHashtags).ThenInclude(ph => ph.Hashtag)
            .Where(p => p.UserId == userId && !p.IsDeleted &&
                (p.Status == PostStatus.PendingApproval || p.Status == PostStatus.AIReviewed || p.Status == PostStatus.Draft))
            .OrderByDescending(p => p.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

        return posts
            .Select(p =>
            {
                var ver = p.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
                if (ver is null) return null;
                var rev = p.AIReviews.Where(r => r.PostVersionId == ver.Id).OrderByDescending(r => r.ReviewedAtUtc).FirstOrDefault();
                return new PendingApprovalItemDto(
                    p.Id,
                    ver.Id,
                    ver.VersionNumber,
                    ver.Title,
                    ver.OpeningHook,
                    ver.MainContent,
                    ver.PracticalExample,
                    ver.CallToAction,
                    ver.ContentHash,
                    p.Status,
                    rev?.OverallScore,
                    rev?.PassedThreshold,
                    rev?.RequiresHumanVerification ?? true,
                    p.PostHashtags.OrderBy(h => h.DisplayOrder).Select(h => h.Hashtag.Tag).ToList(),
                    p.UpdatedAtUtc);
            })
            .Where(x => x is not null)
            .Cast<PendingApprovalItemDto>()
            .ToList();
    }

    public async Task<ApprovalDecisionResultDto> Handle(ApprovePostCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await _db.Posts
            .Include(p => p.Versions)
            .Include(p => p.Approvals)
            .FirstOrDefaultAsync(p => p.Id == request.PostId && p.UserId == userId && !p.IsDeleted, cancellationToken)
            ?? throw new AppException("Post not found.", 404, "NOT_FOUND");

        var targetVersion = request.PostVersionId.HasValue
            ? post.Versions.FirstOrDefault(v => v.Id == request.PostVersionId.Value)
            : post.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();

        if (targetVersion is null)
            throw new AppException("Target version not found.", 404, "VERSION_NOT_FOUND");

        var approval = post.Approve(targetVersion, userId, request.Comments);
        _db.Approvals.Add(approval);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(userId, "Approval", approval.Id.ToString(), "PostApproved",
            new { post.Id, targetVersion.VersionNumber, approval.ApprovedContentHash }, cancellationToken);

        return new ApprovalDecisionResultDto(
            approval.Id, post.Id, targetVersion.Id, approval.ApprovedContentHash,
            approval.Action, post.Status, approval.CreatedAtUtc);
    }

    public async Task<ApprovalDecisionResultDto> Handle(RejectPostCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var post = await _db.Posts
            .Include(p => p.Versions)
            .Include(p => p.Approvals)
            .FirstOrDefaultAsync(p => p.Id == request.PostId && p.UserId == userId && !p.IsDeleted, cancellationToken)
            ?? throw new AppException("Post not found.", 404, "NOT_FOUND");

        var targetVersion = post.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault()
            ?? throw new AppException("No post version found.", 400, "NO_VERSION");

        var approval = post.Reject(targetVersion, userId, request.Reason, request.RequestModification);
        _db.Approvals.Add(approval);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(userId, "Approval", approval.Id.ToString(),
            request.RequestModification ? "PostModificationRequested" : "PostRejected",
            new { post.Id, targetVersion.VersionNumber, request.Reason }, cancellationToken);

        return new ApprovalDecisionResultDto(
            approval.Id, post.Id, targetVersion.Id, approval.ApprovedContentHash,
            approval.Action, post.Status, approval.CreatedAtUtc);
    }
}
