using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Auth;

namespace LinkedInGrowthAgent.API.Controllers;

[EnableRateLimiting("AuthLimiter")]
public class AuthController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public AuthController(IMediator mediator) => _mediator = mediator;

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthTokensResult>>> Register([FromBody] RegisterCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Registration successful");

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthTokensResult>>> Login([FromBody] LoginCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Login successful");

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<ApiResponse<AuthTokensResult>>> Refresh([FromBody] RefreshTokenCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Token refreshed");

    [Authorize]
    [HttpPost("logout")]
    public async Task<ActionResult<ApiResponse<bool>>> Logout([FromBody] LogoutCommand? command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command ?? new LogoutCommand(null), ct), "Logged out");
}
