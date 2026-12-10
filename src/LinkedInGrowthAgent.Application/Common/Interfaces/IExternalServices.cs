using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Common.Interfaces;

public record AuthTokensResult(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    Guid UserId,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles);

public interface IIdentityService
{
    Task<(bool Succeeded, string[] Errors, AuthTokensResult? Tokens)> RegisterAsync(
        string email, string password, string fullName, string? ipAddress, CancellationToken cancellationToken);

    Task<(bool Succeeded, string Error, AuthTokensResult? Tokens)> LoginAsync(
        string email, string password, string? ipAddress, CancellationToken cancellationToken);

    Task<(bool Succeeded, string Error, AuthTokensResult? Tokens)> RefreshTokenAsync(
        string refreshToken, string? ipAddress, CancellationToken cancellationToken);

    Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken cancellationToken);
}

public record AIUsageMetadata(
    string Provider,
    string DeploymentName,
    int PromptTokens,
    int CompletionTokens,
    int TotalTokens,
    decimal EstimatedCostUsd,
    long DurationMs);

public record AICompletionResult<T>(
    T Data,
    string RawJson,
    AIUsageMetadata Usage,
    bool IsMocked);

public interface IAIClient
{
    bool IsConfigured { get; }
    string ActiveDeploymentName { get; }
    Task<AICompletionResult<T>> GenerateStructuredJsonAsync<T>(
        string operationType,
        string systemPrompt,
        string userPrompt,
        double temperature = 0.4,
        int maxTokens = 2000,
        CancellationToken cancellationToken = default) where T : class;

    Task<(bool Connected, string Message, string DeploymentName)> TestConnectionAsync(CancellationToken cancellationToken = default);
}

public record ImageGenerationRequest(
    string Prompt,
    MediaAssetType AssetType,
    string Title,
    string[]? DiagramNodes = null,
    string[]? DiagramEdges = null,
    bool PreferDeterministicDiagram = true);

public record ImageGenerationResult(
    byte[] ContentBytes,
    string ContentType,
    string FileExtension,
    string? SvgSource,
    bool IsDeterministic,
    string ProviderName);

public interface IImageGenerator
{
    Task<ImageGenerationResult> GenerateAsync(ImageGenerationRequest request, CancellationToken cancellationToken = default);
}

public interface IBlobStorageService
{
    Task<(string BlobPath, string PublicUrl)> UploadAsync(
        string containerFolder,
        string fileName,
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<byte[]?> DownloadAsync(string blobPath, CancellationToken cancellationToken = default);
    Task DeleteAsync(string blobPath, CancellationToken cancellationToken = default);
}
