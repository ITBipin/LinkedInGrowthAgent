using System.ServiceModel.Syndication;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Extensions.Logging;
using LinkedInGrowthAgent.Application.Common.Interfaces;

namespace LinkedInGrowthAgent.Infrastructure.Research;

public partial class ResearchFeedClient : IResearchFeedClient
{
    private static readonly (string Name, string Url, string Category)[] PublicFeeds =
    [
        ("Microsoft .NET Blog", "https://devblogs.microsoft.com/dotnet/feed/", ".NET / C# / ASP.NET Core"),
        ("Microsoft Azure Blog", "https://azure.microsoft.com/en-us/blog/feed/", "Azure / Cloud"),
        ("Microsoft DevBlogs AI", "https://devblogs.microsoft.com/semantic-kernel/feed/", "AI + .NET / GenAI / RAG"),
        ("GitHub Engineering", "https://github.blog/engineering/feed/", "Microservices / System Design")
    ];

    private readonly HttpClient _httpClient;
    private readonly ILogger<ResearchFeedClient> _logger;

    public ResearchFeedClient(HttpClient httpClient, ILogger<ResearchFeedClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ExternalResearchItem>> FetchRecentTopicsAsync(CancellationToken cancellationToken = default)
    {
        var results = new List<ExternalResearchItem>();

        foreach (var feed in PublicFeeds)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(8));
                using var stream = await _httpClient.GetStreamAsync(feed.Url, cts.Token);
                using var reader = XmlReader.Create(stream, new XmlReaderSettings { Async = true });
                var syndication = SyndicationFeed.Load(reader);
                if (syndication is null) continue;

                foreach (var item in syndication.Items.Take(4))
                {
                    var title = item.Title?.Text?.Trim();
                    var link = item.Links.FirstOrDefault()?.Uri?.ToString();
                    if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(link)) continue;

                    var rawSummary = item.Summary?.Text ?? string.Empty;
                    var cleanSummary = HtmlTagRegex().Replace(rawSummary, " ").Trim();
                    if (cleanSummary.Length > 600) cleanSummary = cleanSummary[..600] + "...";

                    var pubDate = item.PublishDate != DateTimeOffset.MinValue
                        ? item.PublishDate.UtcDateTime
                        : DateTime.UtcNow;

                    results.Add(new ExternalResearchItem(title, cleanSummary, feed.Name, link, pubDate, feed.Category));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to fetch RSS feed {FeedName} ({Url}); continuing with remaining sources.", feed.Name, feed.Url);
            }
        }

        if (results.Count == 0)
        {
            // Curated official documentation fallback items when network/RSS is unavailable
            results.AddRange(new[]
            {
                new ExternalResearchItem(
                    "ASP.NET Core OpenAPI and Native Resilience Enhancements in .NET 10",
                    "Official Microsoft .NET guidance on building high-throughput APIs with built-in OpenAPI support, hybrid caching, and structured resilience pipelines.",
                    "Microsoft Learn",
                    "https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/overview",
                    DateTime.UtcNow.AddDays(-1),
                    ".NET / C# / ASP.NET Core"),
                new ExternalResearchItem(
                    "Azure OpenAI Structured Outputs and Deterministic JSON Schemas for .NET Services",
                    "Implementing schema-enforced AI responses, token budgeting, and prompt injection defenses in enterprise .NET applications.",
                    "Microsoft Azure Blog",
                    "https://learn.microsoft.com/en-us/azure/ai-services/openai/how-to/structured-outputs",
                    DateTime.UtcNow.AddDays(-2),
                    "AI + .NET / GenAI / RAG"),
                new ExternalResearchItem(
                    "Idempotent Message Processing with Azure Service Bus and SQL Server",
                    "Architectural patterns for avoiding duplicate side effects using idempotency keys, transactional outbox, and reconciliation states.",
                    "Microsoft Architecture Center",
                    "https://learn.microsoft.com/en-us/azure/architecture/patterns/",
                    DateTime.UtcNow.AddDays(-3),
                    "Microservices / System Design")
            });
        }

        return results;
    }

    [GeneratedRegex("<.*?>")]
    private static partial Regex HtmlTagRegex();
}
