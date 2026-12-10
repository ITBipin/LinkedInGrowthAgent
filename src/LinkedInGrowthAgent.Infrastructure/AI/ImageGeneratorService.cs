using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Domain.Enums;
using LinkedInGrowthAgent.Infrastructure.Options;

namespace LinkedInGrowthAgent.Infrastructure.AI;

public class ImageGeneratorService : IImageGenerator
{
    private readonly AzureOpenAIOptions _options;
    private readonly HttpClient _httpClient;
    private readonly ILogger<ImageGeneratorService> _logger;

    public ImageGeneratorService(
        IOptions<AzureOpenAIOptions> options,
        HttpClient httpClient,
        ILogger<ImageGeneratorService> logger)
    {
        _options = options.Value;
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<ImageGenerationResult> GenerateAsync(ImageGenerationRequest request, CancellationToken cancellationToken = default)
    {
        // Prefer deterministic editable SVG diagram for technical architecture diagrams & infographics
        if (request.PreferDeterministicDiagram ||
            request.AssetType == MediaAssetType.Diagram ||
            request.AssetType == MediaAssetType.Infographic ||
            request.AssetType == MediaAssetType.CarouselSlide)
        {
            var svg = BuildDeterministicSvg(request);
            var bytes = Encoding.UTF8.GetBytes(svg);
            return new ImageGenerationResult(bytes, "image/svg+xml", "svg", svg, true, "DeterministicSvgDiagramEngine");
        }

        // Otherwise try Azure OpenAI DALL-E if configured
        bool isConfigured = !string.IsNullOrWhiteSpace(_options.Endpoint) &&
                            !_options.Endpoint.Contains("YOUR-RESOURCE-NAME", StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrWhiteSpace(_options.ApiKey) &&
                            !_options.ApiKey.StartsWith("REPLACE_", StringComparison.OrdinalIgnoreCase);

        if (isConfigured)
        {
            try
            {
                var endpoint = _options.Endpoint.TrimEnd('/');
                var url = $"{endpoint}/openai/deployments/{_options.ImageDeploymentName}/images/generations?api-version={_options.ApiVersion}";
                using var req = new HttpRequestMessage(HttpMethod.Post, url);
                req.Headers.Add("api-key", _options.ApiKey);
                req.Content = new StringContent(JsonSerializer.Serialize(new
                {
                    prompt = request.Prompt,
                    size = "1024x1024",
                    n = 1,
                    response_format = "b64_json"
                }), Encoding.UTF8, "application/json");

                var res = await _httpClient.SendAsync(req, cancellationToken);
                if (res.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(cancellationToken));
                    var b64 = doc.RootElement.GetProperty("data")[0].GetProperty("b64_json").GetString();
                    if (!string.IsNullOrWhiteSpace(b64))
                    {
                        return new ImageGenerationResult(Convert.FromBase64String(b64), "image/png", "png", null, false, "AzureOpenAI-Image");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Azure OpenAI image generation failed; falling back to deterministic SVG visual.");
            }
        }

        var fallbackSvg = BuildDeterministicSvg(request);
        return new ImageGenerationResult(Encoding.UTF8.GetBytes(fallbackSvg), "image/svg+xml", "svg", fallbackSvg, true, "DeterministicSvgFallback");
    }

    private static string BuildDeterministicSvg(ImageGenerationRequest request)
    {
        var nodes = (request.DiagramNodes is { Length: > 0 }
            ? request.DiagramNodes
            : new[] { "Client / Angular UI", ".NET 10 API (CQRS)", "AI + Domain Rules", "SQL Server & Hangfire" })
            .Take(6)
            .ToArray();

        var safeTitle = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(request.Title) ? "Technical Architecture" : request.Title);
        var safeSubtitle = WebUtility.HtmlEncode(request.Prompt.Length > 100 ? request.Prompt[..100] + "..." : request.Prompt);

        var sb = new StringBuilder();
        sb.AppendLine(@"<svg xmlns=""http://www.w3.org/2000/svg"" width=""1200"" height=""630"" viewBox=""0 0 1200 630"">");
        sb.AppendLine(@"  <defs>");
        sb.AppendLine(@"    <linearGradient id=""bg"" x1=""0"" y1=""0"" x2=""1"" y2=""1"">");
        sb.AppendLine(@"      <stop offset=""0%"" stop-color=""#0f172a""/>");
        sb.AppendLine(@"      <stop offset=""100%"" stop-color=""#1e293b""/>");
        sb.AppendLine(@"    </linearGradient>");
        sb.AppendLine(@"    <marker id=""arrow"" viewBox=""0 0 10 10"" refX=""9"" refY=""5"" markerWidth=""7"" markerHeight=""7"" orient=""auto-start-reverse"">");
        sb.AppendLine(@"      <path d=""M 0 1 L 10 5 L 0 9 z"" fill=""#38bdf8""/>");
        sb.AppendLine(@"    </marker>");
        sb.AppendLine(@"  </defs>");
        sb.AppendLine(@"  <rect width=""1200"" height=""630"" fill=""url(#bg)"" rx=""16""/>");
        sb.AppendLine($@"  <text x=""60"" y=""80"" font-family=""Segoe UI, Arial, sans-serif"" font-size=""34"" font-weight=""700"" fill=""#f8fafc"">{safeTitle}</text>");
        sb.AppendLine($@"  <text x=""60"" y=""118"" font-family=""Segoe UI, Arial, sans-serif"" font-size=""17"" fill=""#94a3b8"">{safeSubtitle}</text>");

        int count = nodes.Length;
        int boxWidth = 220;
        int boxHeight = 110;
        int gap = count > 1 ? Math.Max(30, (1080 - count * boxWidth) / (count - 1)) : 0;
        int startX = 60;
        int y = 260;

        for (int i = 0; i < count; i++)
        {
            int x = startX + i * (boxWidth + gap);
            if (x + boxWidth > 1140)
            {
                // Wrap second row for 5-6 nodes
                x = 60 + (i - 3) * 340;
                y = 410;
            }
            else
            {
                y = count > 4 ? 220 : 260;
            }

            var nodeText = WebUtility.HtmlEncode(nodes[i]);
            sb.AppendLine($@"  <rect x=""{x}"" y=""{y}"" width=""{boxWidth}"" height=""{boxHeight}"" rx=""12"" fill=""#0f172a"" stroke=""#38bdf8"" stroke-width=""2""/>");
            sb.AppendLine($@"  <text x=""{x + boxWidth / 2}"" y=""{y + 42}"" text-anchor=""middle"" font-family=""Segoe UI, Arial, sans-serif"" font-size=""13"" fill=""#38bdf8"">STEP {i + 1}</text>");
            sb.AppendLine($@"  <text x=""{x + boxWidth / 2}"" y=""{y + 68}"" text-anchor=""middle"" font-family=""Segoe UI, Arial, sans-serif"" font-size=""16"" font-weight=""600"" fill=""#f1f5f9"">{nodeText}</text>");

            if (i < count - 1 && (count <= 4 || i != 2))
            {
                int x1 = x + boxWidth + 4;
                int x2 = x + boxWidth + gap - 6;
                int midY = y + boxHeight / 2;
                if (x2 > x1)
                {
                    sb.AppendLine($@"  <line x1=""{x1}"" y1=""{midY}"" x2=""{x2}"" y2=""{midY}"" stroke=""#38bdf8"" stroke-width=""2.5"" marker-end=""url(#arrow)""/>");
                }
            }
        }

        sb.AppendLine(@"  <text x=""60"" y=""585"" font-family=""Segoe UI, Arial, sans-serif"" font-size=""14"" fill=""#64748b"">LinkedIn AI Growth Agent • Editable Architecture Diagram</text>");
        sb.AppendLine(@"</svg>");
        return sb.ToString();
    }
}
