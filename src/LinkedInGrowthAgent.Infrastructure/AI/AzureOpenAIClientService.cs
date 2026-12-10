using System.ClientModel;
using System.Diagnostics;
using System.Text.Json;
using Azure.AI.OpenAI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI.Chat;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Infrastructure.Options;

namespace LinkedInGrowthAgent.Infrastructure.AI;

public class AzureOpenAIClientService : IAIClient
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly AzureOpenAIOptions _options;
    private readonly ILogger<AzureOpenAIClientService> _logger;

    public AzureOpenAIClientService(IOptions<AzureOpenAIOptions> options, ILogger<AzureOpenAIClientService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.Endpoint) &&
        !_options.Endpoint.Contains("YOUR-RESOURCE-NAME", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(_options.ApiKey) &&
        !_options.ApiKey.StartsWith("REPLACE_", StringComparison.OrdinalIgnoreCase);

    public string ActiveDeploymentName => _options.DeploymentName;

    public async Task<AICompletionResult<T>> GenerateStructuredJsonAsync<T>(
        string operationType,
        string systemPrompt,
        string userPrompt,
        double temperature = 0.4,
        int maxTokens = 2000,
        CancellationToken cancellationToken = default) where T : class
    {
        var sw = Stopwatch.StartNew();

        if (!IsConfigured)
        {
            if (!_options.UseMockWhenUnconfigured)
                throw new AppException("Azure OpenAI credentials are not configured.", 503, "AZURE_OPENAI_NOT_CONFIGURED");

            _logger.LogInformation("Azure OpenAI not configured; using deterministic fallback provider for {OperationType}.", operationType);
            var mockJson = BuildDeterministicFallbackJson(operationType, userPrompt);
            var parsedMock = JsonSerializer.Deserialize<T>(mockJson, JsonOpts)!;
            sw.Stop();

            return new AICompletionResult<T>(
                parsedMock,
                mockJson,
                new AIUsageMetadata("AzureOpenAI-FallbackMock", _options.DeploymentName, 320, 280, 600, 0m, sw.ElapsedMilliseconds),
                true);
        }

        try
        {
            var client = new AzureOpenAIClient(new Uri(_options.Endpoint), new ApiKeyCredential(_options.ApiKey));
            var chatClient = client.GetChatClient(_options.DeploymentName);

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage(systemPrompt),
                new UserChatMessage(userPrompt)
            };

            var completionOptions = new ChatCompletionOptions
            {
                Temperature = (float)temperature,
                MaxOutputTokenCount = maxTokens,
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
            };

            var response = await chatClient.CompleteChatAsync(messages, completionOptions, cancellationToken);
            sw.Stop();

            var rawText = response.Value.Content.FirstOrDefault()?.Text ?? "{}";
            var parsed = JsonSerializer.Deserialize<T>(rawText, JsonOpts)
                ?? throw new AppException("AI response could not be deserialized into the target contract.", 502, "AI_PARSE_ERROR");

            var inputTokens = response.Value.Usage?.InputTokenCount ?? 0;
            var outputTokens = response.Value.Usage?.OutputTokenCount ?? 0;
            var totalTokens = response.Value.Usage?.TotalTokenCount ?? (inputTokens + outputTokens);
            var estCost = Math.Round((inputTokens * 0.0000025m) + (outputTokens * 0.000010m), 6);

            return new AICompletionResult<T>(
                parsed,
                rawText,
                new AIUsageMetadata("AzureOpenAI", _options.DeploymentName, inputTokens, outputTokens, totalTokens, estCost, sw.ElapsedMilliseconds),
                false);
        }
        catch (Exception ex) when (ex is not AppException)
        {
            _logger.LogError(ex, "Azure OpenAI call failed for {OperationType}.", operationType);
            throw new AppException($"Azure OpenAI request failed: {ex.Message}", 502, "AZURE_OPENAI_ERROR");
        }
    }

    public async Task<(bool Connected, string Message, string DeploymentName)> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
            return (false, "Azure OpenAI Endpoint/ApiKey are placeholders. Running in local fallback mode.", _options.DeploymentName);

        try
        {
            var client = new AzureOpenAIClient(new Uri(_options.Endpoint), new ApiKeyCredential(_options.ApiKey));
            var chatClient = client.GetChatClient(_options.DeploymentName);
            var result = await chatClient.CompleteChatAsync(
                new ChatMessage[] { new UserChatMessage("Reply with JSON: {\"status\":\"ok\"}") },
                new ChatCompletionOptions { MaxOutputTokenCount = 30, ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat() },
                cancellationToken);

            return (true, $"Connected to Azure OpenAI deployment '{_options.DeploymentName}'.", _options.DeploymentName);
        }
        catch (Exception ex)
        {
            return (false, $"Connection test failed: {ex.Message}", _options.DeploymentName);
        }
    }

    private static string BuildDeterministicFallbackJson(string operationType, string userPrompt)
    {
        if (operationType.Equals("ResearchSummarization", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                summary = "Practical engineering release highlighting improvements in .NET runtime performance, cloud-native resilience, and maintainable microservice architecture.",
                relevanceScore = 88.5,
                suggestedPostAngles = new[]
                {
                    "Key architectural trade-offs for Senior .NET Leads evaluating this update",
                    "How this fits into Clean Architecture and production Azure workloads",
                    "Practical migration checklist without over-engineering"
                },
                recommendedPillar = ".NET / C# / ASP.NET Core"
            }, JsonOpts);
        }

        if (operationType.Equals("ContentIdeaGeneration", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                ideas = new[]
                {
                    new { title = "Production Resilience Patterns in .NET 10 Web APIs", angle = "Show concrete timeout, idempotency, and Polly/resilience pipeline patterns.", targetAudience = "Senior .NET Developers & Architects", contentType = "DotNetArchitecture", format = "MediumPost", priorityScore = 90 },
                    new { title = "Modular Monolith vs Microservices: Practical Decision Matrix", angle = "Explain when a clean modular monolith outperforms premature service splitting.", targetAudience = "Technical Leads & Engineering Managers", contentType = "SystemDesign", format = "CarouselContent", priorityScore = 87 },
                    new { title = "Integrating Azure OpenAI Structured JSON Safely in .NET", angle = "Cover strict schema validation, prompt injection guards, and human-in-the-loop review.", targetAudience = "AI + .NET Engineers", contentType = "AiDotNet", format = "DetailedTechnicalPost", priorityScore = 92 }
                }
            }, JsonOpts);
        }

        if (operationType.Equals("ContentQualityReview", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                technicalAccuracyScore = 26,
                audienceRelevanceScore = 18,
                readabilityScore = 13,
                originalityScore = 13,
                professionalToneScore = 9,
                careerAlignmentScore = 9,
                requiresHumanVerification = true,
                sourceVerificationStatus = "PartiallyVerified",
                improvementSuggestions = new[]
                {
                    "Verify any version-specific API signatures against official Microsoft Learn docs before approving.",
                    "Keep the closing question focused on real engineering trade-offs."
                },
                potentialFactualErrors = Array.Empty<string>(),
                unsupportedClaims = Array.Empty<string>()
            }, JsonOpts);
        }

        if (operationType.Equals("GrowthRecommendation", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                topPerformingTopics = new[] { ".NET 10 Architecture & Performance", "AI + .NET Structured Output & RAG", "Clean Architecture & CQRS Trade-offs" },
                bestFormats = new[] { "Medium technical posts with code snippets", "Deterministic architecture diagram posts" },
                underrepresentedPillars = new[] { "Real-world Engineering Lessons", "Azure / Cloud cost & resilience practices" },
                repetitiveTopicWarnings = new[] { "Ensure you alternate between deep .NET internals and Azure system design lessons." },
                nextContentSuggestions = new[]
                {
                    "Break down idempotency keys + Outbox/OutcomeUnknown reconciliation in .NET background workers.",
                    "Compare EF Core 10 query splitting vs projection performance in read-heavy endpoints."
                },
                strategicSummary = "Focus on practical, non-hyped engineering posts backed by concrete code or architecture trade-offs."
            }, JsonOpts);
        }

        if (operationType.Equals("JobIntelligenceAnalysis", StringComparison.OrdinalIgnoreCase) ||
            operationType.Equals("RecruiterOutreachDraft", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                matchScore = 88,
                matchedSkills = new[] { "C#", ".NET", "ASP.NET Core", "Azure", "Microservices", "SQL Server", "Angular" },
                missingSkills = new[] { "Domain-specific compliance experience (verify against JD)" },
                suggestedPostTopics = new[]
                {
                    "Designing resilient Azure Service Bus consumers in .NET 10",
                    "Applying Clean Architecture and CQRS without unnecessary complexity"
                },
                recruiterOutreachDraft = "Hi, I noticed the role aligns closely with my 9+ years building full-stack .NET, Azure, Microservices, and Angular systems. I recently wrote about practical architecture patterns in .NET 10 and would be glad to connect if my background fits what your engineering team is looking for."
            }, JsonOpts);
        }

        // Default: ContentGeneration / PostTransform
        var topicPreview = userPrompt.Split('\n').FirstOrDefault(l => l.StartsWith("Topic", StringComparison.OrdinalIgnoreCase)) ?? "Practical .NET 10 & Azure Engineering";
        return JsonSerializer.Serialize(new
        {
            title = topicPreview.Replace("Topic / Prompt:", "").Trim().Length > 5
                ? topicPreview.Replace("Topic / Prompt:", "").Trim()
                : "Designing Resilient .NET 10 Services Without Over-Engineering",
            openingHook = "Most distributed system bugs I debug in .NET codebases do not come from complex algorithms — they come from missing idempotency and unclear failure states.",
            mainContent = "When building production APIs and background workers with .NET 10, Azure Service Bus, and SQL Server, treating external calls as binary (Success/Fail) creates silent duplicate actions.\n\nInstead, model uncertain outcomes explicitly:\n1. Generate a deterministic idempotency key before calling external APIs.\n2. Persist an intermediate state before the network boundary.\n3. If a timeout occurs, transition to an explicit reconciliation state rather than blind retries.\n\nClean Architecture helps here: keep state transition invariants in Domain entities so neither controllers nor background workers can bypass validation.",
            practicalExample = "var key = $\"pub-{post.Id:N}-{version.ContentHash[..12]}\";\nif (await db.PublishingJobs.AnyAsync(j => j.IdempotencyKey == key)) return;\n// Persist Queued state -> call external API -> reconcile OutcomeUnknown on timeout.",
            callToAction = "How does your team handle uncertain external API timeouts in background workers? Curious to hear your patterns.",
            suggestedVisual = "Architecture flowchart: Domain Invariant -> Idempotency Key -> External API -> Reconciliation State",
            hashtags = new[] { "dotnet", "csharp", "softwarearchitecture", "azure", "microservices" },
            sourceUrls = Array.Empty<string>(),
            contentCategory = ".NET / C# / ASP.NET Core",
            targetAudience = "Senior .NET Developers, Software Architects, Engineering Managers",
            estimatedQualityScore = 88
        }, JsonOpts);
    }
}
