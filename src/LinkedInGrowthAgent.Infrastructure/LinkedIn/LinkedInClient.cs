using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Web;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Infrastructure.Options;

namespace LinkedInGrowthAgent.Infrastructure.LinkedIn;

public class LinkedInClient : ILinkedInClient
{
    private readonly LinkedInOptions _options;
    private readonly HttpClient _httpClient;
    private readonly ILogger<LinkedInClient> _logger;

    public LinkedInClient(IOptions<LinkedInOptions> options, HttpClient httpClient, ILogger<LinkedInClient> logger)
    {
        _options = options.Value;
        _httpClient = httpClient;
        _logger = logger;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.ClientId) &&
        !_options.ClientId.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(_options.ClientSecret) &&
        !_options.ClientSecret.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase);

    public string BuildAuthorizationUrl(string state)
    {
        var query = HttpUtility.ParseQueryString(string.Empty);
        query["response_type"] = "code";
        query["client_id"] = _options.ClientId;
        query["redirect_uri"] = _options.RedirectUri;
        query["state"] = state;
        query["scope"] = _options.Scopes;

        return $"https://www.linkedin.com/oauth/v2/authorization?{query}";
    }

    public async Task<LinkedInOAuthTokenResult> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["redirect_uri"] = _options.RedirectUri
        });

        var res = await _httpClient.PostAsync("https://www.linkedin.com/oauth/v2/accessToken", content, cancellationToken);
        var body = await res.Content.ReadAsStringAsync(cancellationToken);
        if (!res.IsSuccessStatusCode)
            throw new AppException($"LinkedIn token exchange failed ({res.StatusCode}).", 502, "LINKEDIN_TOKEN_ERROR");

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        return new LinkedInOAuthTokenResult(
            root.GetProperty("access_token").GetString() ?? string.Empty,
            root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null,
            root.TryGetProperty("expires_in", out var exp) ? exp.GetInt32() : 5184000,
            root.TryGetProperty("refresh_token_expires_in", out var rtexp) ? rtexp.GetInt32() : null,
            root.TryGetProperty("scope", out var sc) ? sc.GetString() ?? _options.Scopes : _options.Scopes);
    }

    public async Task<LinkedInOAuthTokenResult> RefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret
        });

        var res = await _httpClient.PostAsync("https://www.linkedin.com/oauth/v2/accessToken", content, cancellationToken);
        var body = await res.Content.ReadAsStringAsync(cancellationToken);
        if (!res.IsSuccessStatusCode)
            throw new AppException("LinkedIn refresh token exchange failed.", 502, "LINKEDIN_REFRESH_ERROR");

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        return new LinkedInOAuthTokenResult(
            root.GetProperty("access_token").GetString() ?? string.Empty,
            root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : refreshToken,
            root.TryGetProperty("expires_in", out var exp) ? exp.GetInt32() : 5184000,
            null,
            _options.Scopes);
    }

    public async Task<LinkedInMemberInfo> GetAuthenticatedMemberAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{_options.ApiBaseUrl.TrimEnd('/')}/v2/userinfo");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var res = await _httpClient.SendAsync(req, cancellationToken);
        var body = await res.Content.ReadAsStringAsync(cancellationToken);
        if (!res.IsSuccessStatusCode)
            throw new AppException("Failed to fetch authenticated LinkedIn member identity.", 502, "LINKEDIN_USERINFO_ERROR");

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var sub = root.GetProperty("sub").GetString() ?? string.Empty;
        var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? "LinkedIn Member" : "LinkedIn Member";
        var email = root.TryGetProperty("email", out var e) ? e.GetString() : null;
        return new LinkedInMemberInfo(sub, name, email);
    }

    public async Task<LinkedInPublishResponse> PublishPostAsync(
        string accessToken,
        string memberUrnOrId,
        string formattedText,
        byte[]? imageBytes,
        string? imageContentType,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(accessToken))
        {
            return new LinkedInPublishResponse(false, false, null, null,
                "LinkedIn API credentials or user connection are not active. Use Manual Publishing mode.");
        }

        var authorUrn = memberUrnOrId.StartsWith("urn:li:", StringComparison.OrdinalIgnoreCase)
            ? memberUrnOrId
            : $"urn:li:person:{memberUrnOrId}";

        try
        {
            var payload = new Dictionary<string, object>
            {
                ["author"] = authorUrn,
                ["commentary"] = formattedText,
                ["visibility"] = "PUBLIC",
                ["distribution"] = new
                {
                    feedDistribution = "MAIN_FEED",
                    targetEntities = Array.Empty<object>(),
                    thirdPartyDistributionChannels = Array.Empty<object>()
                },
                ["lifecycleState"] = "PUBLISHED",
                ["isReshareDisabledByAuthor"] = false
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{_options.ApiBaseUrl.TrimEnd('/')}/rest/posts");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            req.Headers.Add("LinkedIn-Version", "202408");
            req.Headers.Add("X-Restli-Protocol-Version", "2.0.0");
            req.Headers.Add("X-Idempotency-Key", idempotencyKey);
            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(20));
            var res = await _httpClient.SendAsync(req, cts.Token);

            if (res.IsSuccessStatusCode)
            {
                var restLiId = res.Headers.TryGetValues("x-restli-id", out var vals) ? vals.FirstOrDefault() : null;
                var postUrl = string.IsNullOrWhiteSpace(restLiId) ? null : $"https://www.linkedin.com/feed/update/{restLiId}/";
                return new LinkedInPublishResponse(true, false, restLiId, postUrl, null);
            }

            var errBody = await res.Content.ReadAsStringAsync(cancellationToken);
            // 5xx or 429 may leave remote state uncertain; 4xx (except 429) is deterministic failure
            bool uncertain = (int)res.StatusCode >= 500 || (int)res.StatusCode == 429;
            return new LinkedInPublishResponse(false, uncertain, null, null,
                $"LinkedIn API returned {(int)res.StatusCode}: {errBody}");
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "LinkedIn publish request timed out; marking OutcomeUnknown to prevent duplicate posts.");
            return new LinkedInPublishResponse(false, true, null, null, "Timeout communicating with LinkedIn API; outcome uncertain.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "LinkedIn publish network error; marking OutcomeUnknown.");
            return new LinkedInPublishResponse(false, true, null, null, $"Network error: {ex.Message}");
        }
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
            throw new AppException("LinkedIn Developer OAuth credentials are not configured.", 400, "LINKEDIN_NOT_CONFIGURED");
    }
}
