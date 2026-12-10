using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Content;
using LinkedInGrowthAgent.Application.Features.Reviews;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.API.Controllers;

[Authorize]
public class ContentController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public ContentController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<PostSummaryDto>>>> GetPosts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] PostStatus? status = null,
        [FromQuery] Guid? pillarId = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new GetPostsQuery(page, pageSize, status, pillarId, search), ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PostDetailDto>>> GetById(Guid id, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetPostByIdQuery(id), ct));

    [HttpPost("generate")]
    public async Task<ActionResult<ApiResponse<PostDetailDto>>> Generate([FromBody] GeneratePostCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Content draft generated");

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PostDetailDto>>> Update(Guid id, [FromBody] UpdatePostRequest body, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new UpdatePostCommand(
            id, body.Title, body.OpeningHook, body.MainContent, body.PracticalExample,
            body.CallToAction, body.SuggestedVisual, body.SourceUrls, body.TargetAudience,
            body.Hashtags, body.ChangeSummary), ct), "Post updated as new version");

    [HttpPost("{id:guid}/regenerate")]
    public async Task<ActionResult<ApiResponse<PostDetailDto>>> Regenerate(Guid id, [FromBody] TransformPostRequest? body, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new TransformPostCommand(
            id, body?.Action ?? PostTransformAction.Regenerate, body?.CustomInstruction, body?.TargetTone), ct), "Post transformed");

    [HttpPost("{id:guid}/review")]
    public async Task<ActionResult<ApiResponse<AIReviewDto>>> Review(Guid id, [FromQuery] Guid? versionId = null, CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new RunAIReviewCommand(id, versionId), ct), "AI quality review completed");

    [HttpGet("{id:guid}/reviews")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AIReviewDto>>>> GetReviews(Guid id, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetPostReviewsQuery(id), ct));

    [HttpPost("{id:guid}/submit-approval")]
    public async Task<ActionResult<ApiResponse<PostDetailDto>>> SubmitForApproval(Guid id, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new SubmitForApprovalCommand(id), ct), "Submitted for human approval");

    [HttpGet("{id:guid}/compare")]
    public async Task<ActionResult<ApiResponse<VersionComparisonDto>>> Compare(Guid id, [FromQuery] int left, [FromQuery] int right, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new ComparePostVersionsQuery(id, left, right), ct));
}

public record UpdatePostRequest(
    string Title,
    string OpeningHook,
    string MainContent,
    string PracticalExample,
    string CallToAction,
    string? SuggestedVisual,
    IReadOnlyList<string> SourceUrls,
    string TargetAudience,
    IReadOnlyList<string> Hashtags,
    string ChangeSummary = "Manual edit");

public record TransformPostRequest(
    PostTransformAction Action = PostTransformAction.Regenerate,
    string? CustomInstruction = null,
    string? TargetTone = null);
