namespace LinkedInGrowthAgent.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
    string CorrelationId { get; }
}

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}

public interface IEncryptionService
{
    string Encrypt(string plainText);
    string Decrypt(string cipherText);
}

public interface IAuditService
{
    Task LogAsync(Guid? userId, string entityType, string entityId, string action, object? details = null, CancellationToken cancellationToken = default);
}

public interface IPromptInjectionGuard
{
    string SanitizeUntrustedInput(string input, int maxLength = 4000);
    bool ContainsSuspiciousPromptInjection(string input);
}
