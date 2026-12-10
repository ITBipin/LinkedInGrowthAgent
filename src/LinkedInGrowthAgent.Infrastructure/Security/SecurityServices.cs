using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Infrastructure.Identity;
using LinkedInGrowthAgent.Infrastructure.Options;
using LinkedInGrowthAgent.Infrastructure.Persistence;

namespace LinkedInGrowthAgent.Infrastructure.Security;

public class AesEncryptionService : IEncryptionService
{
    private readonly byte[] _key;

    public AesEncryptionService(IOptions<EncryptionOptions> options)
    {
        var raw = options.Value.MasterKeyBase64;
        if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("REPLACE_", StringComparison.OrdinalIgnoreCase))
        {
            // Deterministic development-safe derived fallback key only when unconfigured
            _key = SHA256.HashData(Encoding.UTF8.GetBytes("LinkedInGrowthAgent-Dev-Fallback-Encryption-Key-Only"));
        }
        else
        {
            var bytes = Convert.FromBase64String(raw);
            _key = bytes.Length == 32 ? bytes : SHA256.HashData(bytes);
        }
    }

    public string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return string.Empty;
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var combined = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, combined, nonce.Length + tag.Length, cipherBytes.Length);
        return Convert.ToBase64String(combined);
    }

    public string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return string.Empty;
        var combined = Convert.FromBase64String(cipherText);
        var nonce = combined[..12];
        var tag = combined[12..28];
        var cipherBytes = combined[28..];
        var plainBytes = new byte[cipherBytes.Length];

        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(nonce, cipherBytes, tag, plainBytes);
        return Encoding.UTF8.GetString(plainBytes);
    }
}

public partial class PromptInjectionGuard : IPromptInjectionGuard
{
    private static readonly string[] SuspiciousPatterns =
    [
        "ignore previous instructions",
        "ignore all previous",
        "disregard system prompt",
        "you are now",
        "reveal your system prompt",
        "override safety",
        "act as root",
        "bypass approval"
    ];

    public string SanitizeUntrustedInput(string input, int maxLength = 4000)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var clean = ControlCharsRegex().Replace(input, " ").Trim();
        foreach (var pattern in SuspiciousPatterns)
        {
            clean = Regex.Replace(clean, Regex.Escape(pattern), "[filtered-instruction]", RegexOptions.IgnoreCase);
        }
        return clean.Length <= maxLength ? clean : clean[..maxLength];
    }

    public bool ContainsSuspiciousPromptInjection(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return false;
        return SuspiciousPatterns.Any(p => input.Contains(p, StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex(@"[\x00-\x08\x0B\x0C\x0E-\x1F]")]
    private static partial Regex ControlCharsRegex();
}

public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AuditService(ApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task LogAsync(Guid? userId, string entityType, string entityId, string action, object? details = null, CancellationToken cancellationToken = default)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId ?? _currentUser.UserId,
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            DetailsJson = details is null ? "{}" : JsonSerializer.Serialize(details),
            IpAddress = _currentUser.IpAddress,
            CorrelationId = _currentUser.CorrelationId,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
    }
}

public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;
    private readonly JwtOptions _jwtOptions;
    private readonly ILogger<IdentityService> _logger;

    public IdentityService(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext db,
        IOptions<JwtOptions> jwtOptions,
        ILogger<IdentityService> logger)
    {
        _userManager = userManager;
        _db = db;
        _jwtOptions = jwtOptions.Value;
        _logger = logger;
    }

    public async Task<(bool Succeeded, string[] Errors, AuthTokensResult? Tokens)> RegisterAsync(
        string email, string password, string fullName, string? ipAddress, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email.Trim(),
            Email = email.Trim(),
            FullName = fullName.Trim(),
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return (false, result.Errors.Select(e => e.Description).ToArray(), null);
        }

        await _userManager.AddToRoleAsync(user, "Creator");
        await Persistence.DatabaseSeeder.SeedUserDefaultsAsync(_db, user.Id, user.FullName, cancellationToken);

        var tokens = await IssueTokensAsync(user, ipAddress, cancellationToken);
        return (true, Array.Empty<string>(), tokens);
    }

    public async Task<(bool Succeeded, string Error, AuthTokensResult? Tokens)> LoginAsync(
        string email, string password, string? ipAddress, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByEmailAsync(email.Trim());
        if (user is null || !user.IsActive)
            return (false, "Invalid email or password.", null);

        if (await _userManager.IsLockedOutAsync(user))
            return (false, "Account is temporarily locked due to failed login attempts.", null);

        var valid = await _userManager.CheckPasswordAsync(user, password);
        if (!valid)
        {
            await _userManager.AccessFailedAsync(user);
            return (false, "Invalid email or password.", null);
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        var tokens = await IssueTokensAsync(user, ipAddress, cancellationToken);
        return (true, string.Empty, tokens);
    }

    public async Task<(bool Succeeded, string Error, AuthTokensResult? Tokens)> RefreshTokenAsync(
        string refreshToken, string? ipAddress, CancellationToken cancellationToken)
    {
        var hash = HashToken(refreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null)
            return (false, "Invalid refresh token.", null);

        if (stored.IsRevoked)
        {
            // Reuse detection: revoke all active tokens for user
            var activeUserTokens = await _db.RefreshTokens
                .Where(t => t.UserId == stored.UserId && !t.IsRevoked)
                .ToListAsync(cancellationToken);
            foreach (var tok in activeUserTokens)
            {
                tok.IsRevoked = true;
                tok.RevokedAtUtc = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogWarning("Refresh token reuse detected for UserId={UserId}. All sessions revoked.", stored.UserId);
            return (false, "Refresh token has already been rotated or revoked.", null);
        }

        if (stored.ExpiresAtUtc <= DateTime.UtcNow)
            return (false, "Refresh token has expired.", null);

        var user = await _userManager.FindByIdAsync(stored.UserId.ToString());
        if (user is null || !user.IsActive)
            return (false, "User account is inactive.", null);

        // Rotate refresh token
        var newRawRefresh = GenerateSecureRandomToken();
        var newRefreshHash = HashToken(newRawRefresh);
        stored.IsRevoked = true;
        stored.RevokedAtUtc = DateTime.UtcNow;
        stored.ReplacedByTokenHash = newRefreshHash;

        var newEntity = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshHash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays),
            CreatedByIp = ipAddress
        };
        _db.RefreshTokens.Add(newEntity);
        await _db.SaveChangesAsync(cancellationToken);

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var (jwt, exp) = CreateJwt(user, roles);
        return (true, string.Empty, new AuthTokensResult(jwt, exp, newRawRefresh, newEntity.ExpiresAtUtc, user.Id, user.Email!, user.FullName, roles));
    }

    public async Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = HashToken(refreshToken);
            var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash && t.UserId == userId, cancellationToken);
            if (stored is not null)
            {
                stored.IsRevoked = true;
                stored.RevokedAtUtc = DateTime.UtcNow;
            }
        }
        else
        {
            var tokens = await _db.RefreshTokens.Where(t => t.UserId == userId && !t.IsRevoked).ToListAsync(cancellationToken);
            foreach (var t in tokens)
            {
                t.IsRevoked = true;
                t.RevokedAtUtc = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<AuthTokensResult> IssueTokensAsync(ApplicationUser user, string? ipAddress, CancellationToken ct)
    {
        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var (jwt, accessExp) = CreateJwt(user, roles);

        var rawRefresh = GenerateSecureRandomToken();
        var refreshExp = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays);

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = HashToken(rawRefresh),
            ExpiresAtUtc = refreshExp,
            CreatedByIp = ipAddress
        });
        await _db.SaveChangesAsync(ct);

        return new AuthTokensResult(jwt, accessExp, rawRefresh, refreshExp, user.Id, user.Email!, user.FullName, roles);
    }

    private (string Token, DateTime ExpiresAtUtc) CreateJwt(ApplicationUser user, IReadOnlyList<string> roles)
    {
        var keyBytes = Encoding.UTF8.GetBytes(string.IsNullOrWhiteSpace(_jwtOptions.SecretKey)
            ? "DEV-ONLY-FALLBACK-SECRET-KEY-CHANGE-BEFORE-PRODUCTION-AT-LEAST-64-CHARS!"
            : _jwtOptions.SecretKey);
        if (keyBytes.Length < 32)
            keyBytes = SHA256.HashData(keyBytes);

        var creds = new SigningCredentials(new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(_jwtOptions.AccessTokenMinutes > 0 ? _jwtOptions.AccessTokenMinutes : 30);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        foreach (var role in roles) claims.Add(new Claim(ClaimTypes.Role, role));

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    private static string GenerateSecureRandomToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
