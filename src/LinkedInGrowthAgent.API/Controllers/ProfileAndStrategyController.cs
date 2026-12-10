using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Profile;
using LinkedInGrowthAgent.Application.Features.Strategy;

namespace LinkedInGrowthAgent.API.Controllers;

[Authorize]
public class ProfileController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public ProfileController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ProfessionalProfileDto>>> Get(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetProfileQuery(), ct));

    [HttpPut]
    public async Task<ActionResult<ApiResponse<ProfessionalProfileDto>>> Update([FromBody] UpdateProfileCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Profile updated");
}

[Authorize]
[Route("api/strategy")]
public class StrategyController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public StrategyController(IMediator mediator) => _mediator = mediator;

    [HttpGet("pillars")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContentPillarDto>>>> GetPillars(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetContentPillarsQuery(), ct));

    [HttpPut("pillars")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContentPillarDto>>>> UpdatePillars([FromBody] UpdateContentPillarsCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Content pillars updated");

    [HttpGet("weekly-plan")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WeeklyPlanDayDto>>>> GetWeeklyPlan([FromQuery] int postsPerWeek = 5, CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new GenerateWeeklyContentPlanQuery(postsPerWeek), ct));
}
