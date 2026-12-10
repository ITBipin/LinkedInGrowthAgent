using FluentValidation;
using MediatR;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;

namespace LinkedInGrowthAgent.Application.Features.Auth;

public record RegisterCommand(string Email, string Password, string FullName) : IRequest<AuthTokensResult>;
public record LoginCommand(string Email, string Password) : IRequest<AuthTokensResult>;
public record RefreshTokenCommand(string RefreshToken) : IRequest<AuthTokensResult>;
public record LogoutCommand(string? RefreshToken) : IRequest<bool>;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
    }
}

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class AuthCommandHandlers :
    IRequestHandler<RegisterCommand, AuthTokensResult>,
    IRequestHandler<LoginCommand, AuthTokensResult>,
    IRequestHandler<RefreshTokenCommand, AuthTokensResult>,
    IRequestHandler<LogoutCommand, bool>
{
    private readonly IIdentityService _identityService;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public AuthCommandHandlers(IIdentityService identityService, ICurrentUserService currentUser, IAuditService auditService)
    {
        _identityService = identityService;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<AuthTokensResult> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var (succeeded, errors, tokens) = await _identityService.RegisterAsync(
            request.Email, request.Password, request.FullName, _currentUser.IpAddress, cancellationToken);

        if (!succeeded || tokens is null)
            throw new AppException("Registration failed.", 400, "REGISTER_FAILED", errors);

        await _auditService.LogAsync(tokens.UserId, "User", tokens.UserId.ToString(), "UserRegistered",
            new { tokens.Email }, cancellationToken);

        return tokens;
    }

    public async Task<AuthTokensResult> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var (succeeded, error, tokens) = await _identityService.LoginAsync(
            request.Email, request.Password, _currentUser.IpAddress, cancellationToken);

        if (!succeeded || tokens is null)
            throw new AppException(error, 401, "LOGIN_FAILED");

        await _auditService.LogAsync(tokens.UserId, "User", tokens.UserId.ToString(), "UserLoggedIn",
            new { tokens.Email }, cancellationToken);

        return tokens;
    }

    public async Task<AuthTokensResult> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var (succeeded, error, tokens) = await _identityService.RefreshTokenAsync(
            request.RefreshToken, _currentUser.IpAddress, cancellationToken);

        if (!succeeded || tokens is null)
            throw new AppException(error, 401, "TOKEN_REFRESH_FAILED");

        return tokens;
    }

    public async Task<bool> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue) return true;
        await _identityService.LogoutAsync(_currentUser.UserId.Value, request.RefreshToken, cancellationToken);
        await _auditService.LogAsync(_currentUser.UserId, "User", _currentUser.UserId.Value.ToString(), "UserLoggedOut", null, cancellationToken);
        return true;
    }
}
