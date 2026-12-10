using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Approvals;

namespace LinkedInGrowthAgent.API.Controllers;

[Authorize]
public class ApprovalsController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public ApprovalsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PendingApprovalItemDto>>>> GetPending(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetPendingApprovalsQuery(), ct));

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ApiResponse<ApprovalDecisionResultDto>>> Approve(
        Guid id,
        [FromBody] ApproveRequest? body,
        CancellationToken ct) =>
        OkResponse(await _mediator.Send(new ApprovePostCommand(id, body?.PostVersionId, body?.Comments), ct), "Post approved");

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ApiResponse<ApprovalDecisionResultDto>>> Reject(
        Guid id,
        [FromBody] RejectRequest body,
        CancellationToken ct) =>
        OkResponse(await _mediator.Send(new RejectPostCommand(id, body.Reason, body.RequestModification), ct), "Post rejected");
}

public record ApproveRequest(Guid? PostVersionId = null, string? Comments = null);
public record RejectRequest(string Reason, bool RequestModification = false);
