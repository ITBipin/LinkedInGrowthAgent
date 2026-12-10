using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Features.Analytics;

public record CategoryPerformanceDto(string CategoryName, int PublishedCount, int TotalImpressions, decimal AverageEngagementRate);
public record TopPostPerformanceDto(Guid PublishedPostId, Guid PostId, string Title, string PillarName, DateTime PublishedAtUtc, int Impressions, int Reactions, int Comments, int Shares, decimal EngagementRate);
public record FollowerTrendPointDto(DateTime SnapshotDateUtc, int TotalFollowers, int NewFollowers, int ProfileViews, int SearchAppearances, int? RecruiterProfileViews);
public record PublishingFrequencyPointDto(string WeekLabel, int PostsCount);

public record AnalyticsOverviewDto(
    int TotalFollowers,
    int NewFollowersLast30Days,
    int ProfileViewsLast30Days,
    int SearchAppearancesLast30Days,
    int TotalPublishedPosts,
    int TotalImpressions,
    int TotalReactions,
    int TotalComments,
    int TotalShares,
    decimal AverageEngagementRate,
    int PendingApprovalsCount,
    int DraftsCount,
    int ScheduledCount,
    IReadOnlyList<CategoryPerformanceDto> CategoryPerformance,
    IReadOnlyList<TopPostPerformanceDto> TopPosts,
    IReadOnlyList<PublishingFrequencyPointDto> PublishingFrequency,
    bool HasRealMetrics);

public record GetAnalyticsOverviewQuery : IRequest<AnalyticsOverviewDto>;
public record GetPostAnalyticsQuery : IRequest<IReadOnlyList<TopPostPerformanceDto>>;
public record GetFollowerGrowthQuery(int Days = 90) : IRequest<IReadOnlyList<FollowerTrendPointDto>>;

public record ManualProfileMetricInput(
    DateTime SnapshotDateUtc,
    int TotalFollowers,
    int NewFollowers,
    int ProfileViews,
    int SearchAppearances,
    int? RecruiterProfileViews);

public record ManualPostMetricInput(
    Guid PublishedPostId,
    DateTime SnapshotAtUtc,
    int Impressions,
    int Reactions,
    int Comments,
    int Shares,
    int Clicks);

public record ImportAnalyticsCsvCommand(string CsvContent, string ImportType = "Profile") : IRequest<int>;
public record RecordProfileMetricCommand(ManualProfileMetricInput Input) : IRequest<FollowerTrendPointDto>;
public record RecordPostMetricCommand(ManualPostMetricInput Input) : IRequest<TopPostPerformanceDto>;

public class AnalyticsHandlers :
    IRequestHandler<GetAnalyticsOverviewQuery, AnalyticsOverviewDto>,
    IRequestHandler<GetPostAnalyticsQuery, IReadOnlyList<TopPostPerformanceDto>>,
    IRequestHandler<GetFollowerGrowthQuery, IReadOnlyList<FollowerTrendPointDto>>,
    IRequestHandler<ImportAnalyticsCsvCommand, int>,
    IRequestHandler<RecordProfileMetricCommand, FollowerTrendPointDto>,
    IRequestHandler<RecordPostMetricCommand, TopPostPerformanceDto>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public AnalyticsHandlers(IApplicationDbContext db, ICurrentUserService currentUser, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<AnalyticsOverviewDto> Handle(GetAnalyticsOverviewQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var cutoff = DateTime.UtcNow.AddDays(-30);

        var profileMetrics = await _db.ProfileMetrics
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.SnapshotDateUtc)
            .ToListAsync(cancellationToken);

        var latestProfile = profileMetrics.FirstOrDefault();
        var recentProfile = profileMetrics.Where(m => m.SnapshotDateUtc >= cutoff).ToList();

        var published = await _db.PublishedPosts
            .Include(pp => pp.Post).ThenInclude(p => p.ContentPillar)
            .Include(pp => pp.Post).ThenInclude(p => p.Versions)
            .Include(pp => pp.PostMetrics)
            .Where(pp => pp.Post.UserId == userId)
            .ToListAsync(cancellationToken);

        var postStats = published.Select(pp =>
        {
            var latestMetric = pp.PostMetrics.OrderByDescending(m => m.SnapshotAtUtc).FirstOrDefault();
            var title = pp.Post.Versions.FirstOrDefault(v => v.Id == pp.PostVersionId)?.Title ?? "Untitled";
            var pillar = pp.Post.ContentPillar?.Name ?? "Uncategorized";
            return new TopPostPerformanceDto(
                pp.Id, pp.PostId, title, pillar, pp.PublishedAtUtc,
                latestMetric?.Impressions ?? 0,
                latestMetric?.Reactions ?? 0,
                latestMetric?.Comments ?? 0,
                latestMetric?.Shares ?? 0,
                latestMetric?.EngagementRate ?? 0m);
        }).ToList();

        var categoryPerf = postStats
            .GroupBy(p => p.PillarName)
            .Select(g => new CategoryPerformanceDto(
                g.Key,
                g.Count(),
                g.Sum(x => x.Impressions),
                g.Any() ? Math.Round(g.Average(x => x.EngagementRate), 2) : 0m))
            .OrderByDescending(c => c.TotalImpressions)
            .ToList();

        var freq = published
            .GroupBy(pp =>
            {
                var cal = CultureInfo.InvariantCulture.Calendar;
                var wk = cal.GetWeekOfYear(pp.PublishedAtUtc, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
                return $"{pp.PublishedAtUtc.Year}-W{wk:D2}";
            })
            .OrderBy(g => g.Key)
            .TakeLast(12)
            .Select(g => new PublishingFrequencyPointDto(g.Key, g.Count()))
            .ToList();

        var postsCounts = await _db.Posts
            .Where(p => p.UserId == userId && !p.IsDeleted)
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int pendingApprovals = postsCounts.Where(c => c.Status == PostStatus.PendingApproval || c.Status == PostStatus.AIReviewed).Sum(c => c.Count);
        int drafts = postsCounts.Where(c => c.Status == PostStatus.Draft).Sum(c => c.Count);
        int scheduled = postsCounts.Where(c => c.Status == PostStatus.Scheduled).Sum(c => c.Count);

        return new AnalyticsOverviewDto(
            latestProfile?.TotalFollowers ?? 0,
            recentProfile.Sum(r => r.NewFollowers),
            recentProfile.Sum(r => r.ProfileViews),
            recentProfile.Sum(r => r.SearchAppearances),
            published.Count,
            postStats.Sum(p => p.Impressions),
            postStats.Sum(p => p.Reactions),
            postStats.Sum(p => p.Comments),
            postStats.Sum(p => p.Shares),
            postStats.Any() ? Math.Round(postStats.Average(p => p.EngagementRate), 2) : 0m,
            pendingApprovals,
            drafts,
            scheduled,
            categoryPerf,
            postStats.OrderByDescending(p => p.EngagementRate).ThenByDescending(p => p.Impressions).Take(10).ToList(),
            freq,
            profileMetrics.Count > 0 || postStats.Any(p => p.Impressions > 0));
    }

    public async Task<IReadOnlyList<TopPostPerformanceDto>> Handle(GetPostAnalyticsQuery request, CancellationToken cancellationToken)
    {
        var overview = await Handle(new GetAnalyticsOverviewQuery(), cancellationToken);
        return overview.TopPosts;
    }

    public async Task<IReadOnlyList<FollowerTrendPointDto>> Handle(GetFollowerGrowthQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var cutoff = DateTime.UtcNow.AddDays(-Math.Clamp(request.Days, 7, 365));

        var metrics = await _db.ProfileMetrics
            .Where(m => m.UserId == userId && m.SnapshotDateUtc >= cutoff)
            .OrderBy(m => m.SnapshotDateUtc)
            .ToListAsync(cancellationToken);

        return metrics.Select(m => new FollowerTrendPointDto(
            m.SnapshotDateUtc, m.TotalFollowers, m.NewFollowers,
            m.ProfileViews, m.SearchAppearances, m.RecruiterProfileViews)).ToList();
    }

    public async Task<int> Handle(ImportAnalyticsCsvCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        if (string.IsNullOrWhiteSpace(request.CsvContent))
            throw new AppException("CSV content is empty.", 400, "EMPTY_CSV");

        var lines = request.CsvContent.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
            throw new AppException("CSV must include header row and at least one data row.", 400, "INVALID_CSV");

        int imported = 0;
        foreach (var line in lines.Skip(1))
        {
            var cols = line.Split(',').Select(c => c.Trim()).ToArray();
            if (cols.Length < 4) continue;

            if (DateTime.TryParse(cols[0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var date) &&
                int.TryParse(cols[1], out var followers) &&
                int.TryParse(cols[2], out var newFollowers) &&
                int.TryParse(cols[3], out var profileViews))
            {
                int searchAppearances = cols.Length > 4 && int.TryParse(cols[4], out var sa) ? sa : 0;
                int? recruiterViews = cols.Length > 5 && int.TryParse(cols[5], out var rv) ? rv : null;

                _db.ProfileMetrics.Add(new ProfileMetric
                {
                    UserId = userId,
                    SnapshotDateUtc = DateTime.SpecifyKind(date, DateTimeKind.Utc),
                    TotalFollowers = followers,
                    NewFollowers = newFollowers,
                    ProfileViews = profileViews,
                    SearchAppearances = searchAppearances,
                    RecruiterProfileViews = recruiterViews,
                    Source = MetricSource.ManualCsvImport
                });
                imported++;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "ProfileMetric", "CSV", "AnalyticsCsvImported", new { RowsImported = imported }, cancellationToken);
        return imported;
    }

    public async Task<FollowerTrendPointDto> Handle(RecordProfileMetricCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var metric = new ProfileMetric
        {
            UserId = userId,
            SnapshotDateUtc = DateTime.SpecifyKind(request.Input.SnapshotDateUtc, DateTimeKind.Utc),
            TotalFollowers = request.Input.TotalFollowers,
            NewFollowers = request.Input.NewFollowers,
            ProfileViews = request.Input.ProfileViews,
            SearchAppearances = request.Input.SearchAppearances,
            RecruiterProfileViews = request.Input.RecruiterProfileViews,
            Source = MetricSource.ManualEntry
        };

        _db.ProfileMetrics.Add(metric);
        await _db.SaveChangesAsync(cancellationToken);

        return new FollowerTrendPointDto(
            metric.SnapshotDateUtc, metric.TotalFollowers, metric.NewFollowers,
            metric.ProfileViews, metric.SearchAppearances, metric.RecruiterProfileViews);
    }

    public async Task<TopPostPerformanceDto> Handle(RecordPostMetricCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var published = await _db.PublishedPosts
            .Include(pp => pp.Post).ThenInclude(p => p.ContentPillar)
            .Include(pp => pp.Post).ThenInclude(p => p.Versions)
            .FirstOrDefaultAsync(pp => pp.Id == request.Input.PublishedPostId && pp.Post.UserId == userId, cancellationToken)
            ?? throw new AppException("Published post not found.", 404, "NOT_FOUND");

        var rate = PostMetric.CalculateEngagementRate(
            request.Input.Impressions, request.Input.Reactions, request.Input.Comments, request.Input.Shares, request.Input.Clicks);

        var metric = new PostMetric
        {
            PublishedPostId = published.Id,
            SnapshotAtUtc = DateTime.SpecifyKind(request.Input.SnapshotAtUtc, DateTimeKind.Utc),
            Impressions = request.Input.Impressions,
            Reactions = request.Input.Reactions,
            Comments = request.Input.Comments,
            Shares = request.Input.Shares,
            Clicks = request.Input.Clicks,
            EngagementRate = rate,
            Source = MetricSource.ManualEntry
        };

        _db.PostMetrics.Add(metric);
        await _db.SaveChangesAsync(cancellationToken);

        var title = published.Post.Versions.FirstOrDefault(v => v.Id == published.PostVersionId)?.Title ?? "Untitled";
        return new TopPostPerformanceDto(
            published.Id, published.PostId, title, published.Post.ContentPillar?.Name ?? "General",
            published.PublishedAtUtc, metric.Impressions, metric.Reactions, metric.Comments, metric.Shares, metric.EngagementRate);
    }
}
