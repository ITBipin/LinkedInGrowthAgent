using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;

namespace LinkedInGrowthAgent.Application.Features.LinkedIn;

public record LinkedInStatusDto(
    bool IsApiConfigured,
    bool IsConnected,
    string? MemberId,
    string? MemberName,
    string? MemberEmail,
    string? Scopes,
    DateTime? TokenExpiresAtUtc,
    bool ManualFallbackAvailable);

public record GetLinkedInStatusQuery : IRequest<LinkedInStatusDto>;
public record GetLinkedInAuthUrlQuery(string State) : IRequest<string>;
public record CompleteLinkedInCallbackCommand(string Code, string State) : IRequest<LinkedInStatusDto>;
public record DisconnectLinkedInCommand : IRequest<bool>;

public class LinkedInHandlers :
    IRequestHandler<GetLinkedInStatusQuery, LinkedInStatusDto>,
    IRequestHandler<GetLinkedInAuthUrlQuery, string>,
    IRequestHandler<CompleteLinkedInCallbackCommand, LinkedInStatusDto>,
    IRequestHandler<DisconnectLinkedInCommand, bool>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ILinkedInClient _linkedIn;
    private readonly IEncryptionService _encryption;
    private readonly IAuditService _audit;

    public LinkedInHandlers(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ILinkedInClient linkedIn,
        IEncryptionService encryption,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _linkedIn = linkedIn;
        _encryption = encryption;
        _audit = audit;
    }

    public async Task<LinkedInStatusDto> Handle(GetLinkedInStatusQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var conn = await _db.LinkedInConnections.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        return new LinkedInStatusDto(
            _linkedIn.IsConfigured,
            conn?.IsConnected ?? false,
            conn?.LinkedInMemberId,
            conn?.MemberName,
            conn?.MemberEmail,
            conn?.Scopes,
            conn?.TokenExpiresAtUtc,
            true);
    }

    public Task<string> Handle(GetLinkedInAuthUrlQuery request, CancellationToken cancellationToken)
    {
        if (!_linkedIn.IsConfigured)
            throw new AppException("LinkedIn OAuth ClientId/ClientSecret are not configured. Configure credentials or use Manual Publishing fallback.", 400, "LINKEDIN_NOT_CONFIGURED");

        return Task.FromResult(_linkedIn.BuildAuthorizationUrl(request.State));
    }

    public async Task<LinkedInStatusDto> Handle(CompleteLinkedInCallbackCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var tokens = await _linkedIn.ExchangeCodeAsync(request.Code, cancellationToken);
        var member = await _linkedIn.GetAuthenticatedMemberAsync(tokens.AccessToken, cancellationToken);

        var conn = await _db.LinkedInConnections.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (conn is null)
        {
            conn = new LinkedInConnection { UserId = userId };
            _db.LinkedInConnections.Add(conn);
        }

        conn.LinkedInMemberId = member.MemberId;
        conn.MemberName = member.FullName;
        conn.MemberEmail = member.Email;
        conn.EncryptedAccessToken = _encryption.Encrypt(tokens.AccessToken);
        conn.EncryptedRefreshToken = string.IsNullOrEmpty(tokens.RefreshToken) ? null : _encryption.Encrypt(tokens.RefreshToken);
        conn.Scopes = tokens.Scope;
        conn.TokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(tokens.ExpiresInSeconds);
        conn.RefreshTokenExpiresAtUtc = tokens.RefreshExpiresInSeconds.HasValue
            ? DateTime.UtcNow.AddSeconds(tokens.RefreshExpiresInSeconds.Value)
            : null;
        conn.IsConnected = true;
        conn.LastSyncedAtUtc = DateTime.UtcNow;
        conn.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "LinkedInConnection", conn.Id.ToString(), "LinkedInConnected",
            new { member.MemberId, conn.Scopes }, cancellationToken);

        return await Handle(new GetLinkedInStatusQuery(), cancellationToken);
    }

    public async Task<bool> Handle(DisconnectLinkedInCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var conn = await _db.LinkedInConnections.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (conn is null) return true;

        conn.IsConnected = false;
        conn.EncryptedAccessToken = string.Empty;
        conn.EncryptedRefreshToken = null;
        conn.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "LinkedInConnection", conn.Id.ToString(), "LinkedInDisconnected", null, cancellationToken);
        return true;
    }
}
