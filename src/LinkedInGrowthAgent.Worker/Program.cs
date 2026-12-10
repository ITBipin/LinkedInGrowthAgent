using Hangfire;
using Microsoft.Extensions.Options;
using Serilog;
using LinkedInGrowthAgent.Application;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Infrastructure;
using LinkedInGrowthAgent.Infrastructure.BackgroundJobs;
using LinkedInGrowthAgent.Infrastructure.Options;

var builder = Host.CreateApplicationBuilder(args);

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();

builder.Services.AddSerilog();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, configureHangfire: true, configureJwtAuth: false);
builder.Services.AddScoped<ICurrentUserService, WorkerCurrentUserService>();
builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = Environment.ProcessorCount * 2;
    options.Queues = ["default", "publishing", "research"];
});

var host = builder.Build();

// Register configurable recurring jobs
using (var scope = host.Services.CreateScope())
{
    var schedulerOpts = scope.ServiceProvider.GetRequiredService<IOptions<SchedulerOptions>>().Value;
    if (schedulerOpts.EnableRecurringJobs)
    {
        var recurring = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
        var tz = TimeZoneInfo.FindSystemTimeZoneById(
            string.IsNullOrWhiteSpace(schedulerOpts.DefaultTimezone) ? "Asia/Kolkata" : schedulerOpts.DefaultTimezone);

        recurring.AddOrUpdate<RecurringAgentJobs>(
            "discover-technical-topics",
            j => j.DiscoverDailyTopicsAsync(CancellationToken.None),
            schedulerOpts.TopicDiscoveryCron,
            new RecurringJobOptions { TimeZone = tz });

        recurring.AddOrUpdate<RecurringAgentJobs>(
            "generate-content-ideas",
            j => j.GenerateDailyIdeasAsync(CancellationToken.None),
            schedulerOpts.IdeaGenerationCron,
            new RecurringJobOptions { TimeZone = tz });

        recurring.AddOrUpdate<RecurringAgentJobs>(
            "generate-daily-drafts",
            j => j.GenerateDailyDraftsAsync(CancellationToken.None),
            schedulerOpts.DraftGenerationCron,
            new RecurringJobOptions { TimeZone = tz });

        recurring.AddOrUpdate<RecurringAgentJobs>(
            "check-publishing-queue",
            j => j.ProcessPublishingQueueAsync(CancellationToken.None),
            schedulerOpts.PublishingQueueCron,
            new RecurringJobOptions { TimeZone = tz });

        recurring.AddOrUpdate<RecurringAgentJobs>(
            "daily-analytics-sync",
            j => j.SyncAnalyticsAsync(CancellationToken.None),
            schedulerOpts.AnalyticsSyncCron,
            new RecurringJobOptions { TimeZone = tz });

        recurring.AddOrUpdate<RecurringAgentJobs>(
            "weekly-performance-report",
            j => j.GenerateWeeklyReportAsync(CancellationToken.None),
            schedulerOpts.WeeklyReportCron,
            new RecurringJobOptions { TimeZone = tz });
    }
}

await host.RunAsync();

public class WorkerCurrentUserService : ICurrentUserService
{
    public Guid? UserId => null;
    public string? Email => "worker@linkedingrowthagent.local";
    public bool IsAuthenticated => false;
    public string? IpAddress => "127.0.0.1";
    public string CorrelationId { get; } = $"worker-{Guid.NewGuid():N}";
}
