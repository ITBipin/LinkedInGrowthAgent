using LinkedInGrowthAgent.Domain.Common;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Domain.Entities;

public class Post : SoftDeletableEntity
{
    public Guid UserId { get; set; }
    public Guid? ContentPillarId { get; set; }
    public ContentPillar? ContentPillar { get; set; }
    public Guid? ContentIdeaId { get; set; }
    public ContentIdea? ContentIdea { get; set; }
    public Guid? ResearchTopicId { get; set; }
    public ResearchTopic? ResearchTopic { get; set; }

    public ContentType ContentType { get; set; } = ContentType.EducationalTechnical;
    public ContentFormat Format { get; set; } = ContentFormat.MediumPost;
    public PostStatus Status { get; set; } = PostStatus.Draft;
    public int CurrentVersionNumber { get; set; }
    public Guid? ApprovedVersionId { get; set; }
    public DateTime? ScheduledForUtc { get; set; }

    public ICollection<PostVersion> Versions { get; set; } = new List<PostVersion>();
    public ICollection<PostHashtag> PostHashtags { get; set; } = new List<PostHashtag>();
    public ICollection<MediaAsset> MediaAssets { get; set; } = new List<MediaAsset>();
    public ICollection<AIReview> AIReviews { get; set; } = new List<AIReview>();
    public ICollection<Approval> Approvals { get; set; } = new List<Approval>();
    public ICollection<PublishingJob> PublishingJobs { get; set; } = new List<PublishingJob>();
    public ICollection<PublishedPost> PublishedPosts { get; set; } = new List<PublishedPost>();

    public PostVersion AddVersion(
        string title,
        string openingHook,
        string mainContent,
        string practicalExample,
        string callToAction,
        string? suggestedVisual,
        string sourceUrlsJson,
        string targetAudience,
        Guid createdByUserId,
        string changeSummary = "Content updated")
    {
        if (Status == PostStatus.Published || Status == PostStatus.Publishing)
        {
            throw new DomainException("Cannot edit a post that is currently publishing or already published.", "POST_IMMUTABLE");
        }

        // Editing after approval invalidates prior approval and requires reapproval
        if (Status == PostStatus.Approved || Status == PostStatus.Scheduled)
        {
            InvalidateActiveApprovals("Content edited after approval; reapproval required.");
            ApprovedVersionId = null;
            ScheduledForUtc = null;
            Status = PostStatus.Draft;
        }
        else if (Status == PostStatus.Rejected || Status == PostStatus.AIReviewed || Status == PostStatus.PendingApproval)
        {
            Status = PostStatus.Draft;
        }

        CurrentVersionNumber += 1;
        var hash = ContentHashHelper.ComputePostVersionHash(
            title, openingHook, mainContent, practicalExample, callToAction, suggestedVisual);

        var version = new PostVersion
        {
            PostId = Id,
            VersionNumber = CurrentVersionNumber,
            Title = title.Trim(),
            OpeningHook = openingHook.Trim(),
            MainContent = mainContent.Trim(),
            PracticalExample = practicalExample.Trim(),
            CallToAction = callToAction.Trim(),
            SuggestedVisual = suggestedVisual?.Trim(),
            SourceUrlsJson = string.IsNullOrWhiteSpace(sourceUrlsJson) ? "[]" : sourceUrlsJson,
            TargetAudience = targetAudience.Trim(),
            ContentHash = hash,
            ChangeSummary = changeSummary,
            CreatedByUserId = createdByUserId,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        Versions.Add(version);
        UpdatedAtUtc = DateTime.UtcNow;
        return version;
    }

    public void MarkAIReviewPending()
    {
        if (Status == PostStatus.Published || Status == PostStatus.Publishing)
            throw new DomainException("Cannot review a publishing or published post.", "INVALID_TRANSITION");

        Status = PostStatus.AIReviewPending;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void MarkAIReviewed()
    {
        if (Status != PostStatus.AIReviewPending && Status != PostStatus.Draft)
            throw new DomainException($"Cannot transition to AIReviewed from {Status}.", "INVALID_TRANSITION");

        Status = PostStatus.AIReviewed;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void SubmitForApproval()
    {
        if (Status != PostStatus.Draft && Status != PostStatus.AIReviewed && Status != PostStatus.Rejected)
            throw new DomainException($"Cannot submit post for approval from status {Status}.", "INVALID_TRANSITION");

        if (!Versions.Any())
            throw new DomainException("Cannot submit a post without any content version.", "NO_VERSION");

        Status = PostStatus.PendingApproval;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public Approval Approve(PostVersion targetVersion, Guid userId, string? comments)
    {
        if (targetVersion.PostId != Id)
            throw new DomainException("Target version does not belong to this post.", "VERSION_MISMATCH");

        if (Status == PostStatus.Published || Status == PostStatus.Publishing)
            throw new DomainException("Post is already publishing or published.", "INVALID_TRANSITION");

        if (Status != PostStatus.PendingApproval && Status != PostStatus.AIReviewed && Status != PostStatus.Draft)
            throw new DomainException($"Cannot approve post in status {Status}.", "INVALID_TRANSITION");

        var expectedHash = ContentHashHelper.ComputePostVersionHash(
            targetVersion.Title,
            targetVersion.OpeningHook,
            targetVersion.MainContent,
            targetVersion.PracticalExample,
            targetVersion.CallToAction,
            targetVersion.SuggestedVisual);

        if (!string.Equals(expectedHash, targetVersion.ContentHash, StringComparison.Ordinal))
            throw new DomainException("Content hash mismatch detected; approval rejected for safety.", "HASH_MISMATCH");

        InvalidateActiveApprovals("Superseded by newer approval decision.");

        var approval = new Approval
        {
            PostId = Id,
            PostVersionId = targetVersion.Id,
            ApprovedContentHash = targetVersion.ContentHash,
            Action = ApprovalAction.Approved,
            DecisionByUserId = userId,
            Comments = comments,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        Approvals.Add(approval);
        ApprovedVersionId = targetVersion.Id;
        Status = PostStatus.Approved;
        UpdatedAtUtc = DateTime.UtcNow;
        return approval;
    }

    public Approval Reject(PostVersion targetVersion, Guid userId, string reason, bool modificationRequested = false)
    {
        if (targetVersion.PostId != Id)
            throw new DomainException("Target version does not belong to this post.", "VERSION_MISMATCH");

        if (Status == PostStatus.Published || Status == PostStatus.Publishing)
            throw new DomainException("Cannot reject a publishing or published post.", "INVALID_TRANSITION");

        InvalidateActiveApprovals("Rejected by user.");
        ApprovedVersionId = null;
        ScheduledForUtc = null;

        var approval = new Approval
        {
            PostId = Id,
            PostVersionId = targetVersion.Id,
            ApprovedContentHash = targetVersion.ContentHash,
            Action = modificationRequested ? ApprovalAction.ModificationRequested : ApprovalAction.Rejected,
            DecisionByUserId = userId,
            Comments = reason,
            IsActive = false,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        Approvals.Add(approval);
        Status = PostStatus.Rejected;
        UpdatedAtUtc = DateTime.UtcNow;
        return approval;
    }

    public void Schedule(DateTime scheduledForUtc)
    {
        if (Status != PostStatus.Approved && Status != PostStatus.Scheduled)
            throw new DomainException("Only explicitly approved posts can be scheduled.", "APPROVAL_REQUIRED");

        if (!HasValidActiveApproval())
            throw new DomainException("Post does not have an active, hash-verified approval.", "APPROVAL_INVALID");

        ScheduledForUtc = DateTime.SpecifyKind(scheduledForUtc, DateTimeKind.Utc);
        Status = PostStatus.Scheduled;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void MarkPublishing()
    {
        if (!HasValidActiveApproval())
            throw new DomainException("Publishing blocked: no valid active human approval for current version.", "APPROVAL_REQUIRED");

        if (Status != PostStatus.Approved && Status != PostStatus.Scheduled && Status != PostStatus.Failed)
            throw new DomainException($"Post cannot begin publishing from status {Status}.", "INVALID_TRANSITION");

        Status = PostStatus.Publishing;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void MarkPublished()
    {
        if (Status != PostStatus.Publishing && Status != PostStatus.OutcomeUnknown)
            throw new DomainException($"Only Publishing or reconciled OutcomeUnknown posts can transition to Published. Current: {Status}", "INVALID_TRANSITION");

        Status = PostStatus.Published;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void MarkFailed()
    {
        if (Status != PostStatus.Publishing && Status != PostStatus.Scheduled && Status != PostStatus.OutcomeUnknown)
            throw new DomainException($"Cannot mark post Failed from {Status}.", "INVALID_TRANSITION");

        Status = PostStatus.Failed;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void MarkOutcomeUnknown()
    {
        if (Status != PostStatus.Publishing)
            throw new DomainException($"Can only mark OutcomeUnknown from Publishing. Current: {Status}", "INVALID_TRANSITION");

        Status = PostStatus.OutcomeUnknown;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public bool HasValidActiveApproval()
    {
        if (!ApprovedVersionId.HasValue) return false;
        var version = Versions.FirstOrDefault(v => v.Id == ApprovedVersionId.Value);
        if (version is null) return false;

        var activeApproval = Approvals.FirstOrDefault(a =>
            a.PostVersionId == version.Id &&
            a.Action == ApprovalAction.Approved &&
            a.IsActive);

        return activeApproval is not null &&
               string.Equals(activeApproval.ApprovedContentHash, version.ContentHash, StringComparison.Ordinal);
    }

    private void InvalidateActiveApprovals(string reason)
    {
        foreach (var approval in Approvals.Where(a => a.IsActive))
        {
            approval.IsActive = false;
            approval.InvalidatedAtUtc = DateTime.UtcNow;
            approval.InvalidationReason = reason;
            approval.UpdatedAtUtc = DateTime.UtcNow;
        }
    }
}

public class PostVersion : BaseEntity
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public int VersionNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string OpeningHook { get; set; } = string.Empty;
    public string MainContent { get; set; } = string.Empty;
    public string PracticalExample { get; set; } = string.Empty;
    public string CallToAction { get; set; } = string.Empty;
    public string? SuggestedVisual { get; set; }
    public string SourceUrlsJson { get; set; } = "[]";
    public string TargetAudience { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string ChangeSummary { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }

    public ICollection<AIReview> AIReviews { get; set; } = new List<AIReview>();
    public ICollection<Approval> Approvals { get; set; } = new List<Approval>();

    public string FormatForLinkedIn(IEnumerable<string>? hashtags = null)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(OpeningHook)) parts.Add(OpeningHook.Trim());
        if (!string.IsNullOrWhiteSpace(MainContent)) parts.Add(MainContent.Trim());
        if (!string.IsNullOrWhiteSpace(PracticalExample)) parts.Add(PracticalExample.Trim());
        if (!string.IsNullOrWhiteSpace(CallToAction)) parts.Add(CallToAction.Trim());

        var tagList = hashtags?
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.StartsWith('#') ? t.Trim() : $"#{t.Trim()}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (tagList is { Count: > 0 })
            parts.Add(string.Join(" ", tagList));

        return string.Join("\n\n", parts);
    }
}

public class Hashtag : BaseEntity
{
    public string Tag { get; set; } = string.Empty;
    public string NormalizedTag { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public int UsageCount { get; set; }

    public ICollection<PostHashtag> PostHashtags { get; set; } = new List<PostHashtag>();
}

public class PostHashtag
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid HashtagId { get; set; }
    public Hashtag Hashtag { get; set; } = null!;
    public int DisplayOrder { get; set; }
}
