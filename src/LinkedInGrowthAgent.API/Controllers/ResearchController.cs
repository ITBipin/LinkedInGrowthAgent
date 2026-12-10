using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Research;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.API.Controllers;

[Authorize]
public class ResearchController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public ResearchController(IMediator mediator) => _mediator = mediator;

    [HttpGet("topics")]
    public async Task<ActionResult<ApiResponse<PagedResult<ResearchTopicDto>>>> GetTopics(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] ResearchTopicStatus? status = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new GetResearchTopicsQuery(page, pageSize, status, search), ct));

    [HttpGet("topics/{id:guid}")]
    public async Task<ActionResult<ApiResponse<ResearchTopicDto>>> GetTopicById(Guid id, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetResearchTopicByIdQuery(id), ct));

    [HttpPost("generate")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ResearchTopicDto>>>> Discover([FromBody] DiscoverResearchTopicsCommand? command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command ?? new DiscoverResearchTopicsCommand(), ct), "Topics discovered");

    [HttpPost("topics/{id:guid}/ideas")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContentIdeaDto>>>> GenerateIdeas(Guid id, [FromQuery] int count = 3, CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new GenerateIdeasFromTopicCommand(id, count), ct), "Content ideas generated");

    [HttpGet("ideas")]
    public async Task<ActionResult<ApiResponse<PagedResult<ContentIdeaDto>>>> GetIdeas(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] ContentIdeaStatus? status = null,
        CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new GetContentIdeasQuery(page, pageSize, status), ct));
}
