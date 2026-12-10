namespace LinkedInGrowthAgent.Application.Common.Interfaces;

public record ExternalResearchItem(
    string Title,
    string Summary,
    string SourceName,
    string SourceUrl,
    DateTime PublishedAtUtc,
    string SuggestedCategory);

public interface IResearchFeedClient
{
    Task<IReadOnlyList<ExternalResearchItem>> FetchRecentTopicsAsync(CancellationToken cancellationToken = default);
}

public record LinkedInMemberInfo(string MemberId, string FullName, string? Email);

public record LinkedInPublishResponse(
    bool Succeeded,
    bool IsOutcomeUncertain,
    string? ExternalPostId,
    string? ExternalPostUrl,
    string? ErrorMessage);

public record LinkedInOAuthTokenResult(
    string AccessToken,
    string? RefreshToken,
    int ExpiresInSeconds,
    int? RefreshExpiresInSeconds,
    string Scope);

public interface ILinkedInClient
{
    bool IsConfigured { get; }
    string BuildAuthorizationUrl(string state);
    Task<LinkedInOAuthTokenResult> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<LinkedInOAuthTokenResult> RefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default);
    Task<LinkedInMemberInfo> GetAuthenticatedMemberAsync(string accessToken, CancellationToken cancellationToken = default);
    Task<LinkedInPublishResponse> PublishPostAsync(
        string accessToken,
        string memberUrnOrId,
        string formattedText,
        byte[]? imageBytes,
        string? imageContentType,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}

public interface IJobScheduler
{
    string SchedulePost(Guid publishingJobId, DateTimeOffset scheduledForUtc);
    string EnqueueImmediatePublish(Guid publishingJobId);
    string EnqueueAIReview(Guid postId, Guid postVersionId);
    bool CancelScheduledJob(string? hangfireJobId);
}

public interface IPublishingExecutor
{
    Task ExecutePublishingJobAsync(Guid publishingJobId, CancellationToken cancellationToken = default);
}
