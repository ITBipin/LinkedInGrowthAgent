using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Publishing;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.API.Controllers;

[Authorize]
public class PublishingController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public PublishingController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PublishingJobDto>>>> GetQueue(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetPublishingQueueQuery(), ct));

    [HttpGet("history")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PublishedPostDto>>>> GetHistory(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetPublishingHistoryQuery(), ct));

    [HttpPost("{id:guid}/publish")]
    public async Task<ActionResult<ApiResponse<PublishingJobDto>>> PublishNow(
        Guid id,
        [FromBody] PublishNowRequest? body,
        CancellationToken ct) =>
        OkResponse(await _mediator.Send(new PublishPostNowCommand(
            id, body?.Mode ?? PublishMode.LinkedInApi, body?.IdempotencyKey), ct), "Publishing executed");

    [HttpPost("{id:guid}/schedule")]
    public async Task<ActionResult<ApiResponse<PublishingJobDto>>> Schedule(
        Guid id,
        [FromBody] ScheduleRequest body,
        CancellationToken ct) =>
        OkResponse(await _mediator.Send(new SchedulePostCommand(id, body.ScheduledForUtc, body.Mode), ct), "Post scheduled");

    [HttpPost("{id:guid}/manual")]
    public async Task<ActionResult<ApiResponse<PublishedPostDto>>> RecordManualPublish(
        Guid id,
        [FromBody] ManualPublishRequest body,
        CancellationToken ct) =>
        OkResponse(await _mediator.Send(new RecordManualPublishCommand(id, body.ExternalPostUrl, body.ExternalLinkedInPostId), ct), "Manual publish recorded");

    [HttpPost("jobs/{jobId:guid}/reconcile")]
    public async Task<ActionResult<ApiResponse<PublishingJobDto>>> Reconcile(
        Guid jobId,
        [FromBody] ReconcileRequest body,
        CancellationToken ct) =>
        OkResponse(await _mediator.Send(new ReconcileOutcomeUnknownCommand(
            jobId, body.DidPublishSucceed, body.ExternalPostUrl, body.ExternalLinkedInPostId, body.Notes), ct), "Outcome reconciled");

    [HttpPost("jobs/{jobId:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<bool>>> Cancel(Guid jobId, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new CancelScheduledJobCommand(jobId), ct), "Scheduled job cancelled");
}

public record PublishNowRequest(PublishMode Mode = PublishMode.LinkedInApi, string? IdempotencyKey = null);
public record ScheduleRequest(DateTime ScheduledForUtc, PublishMode Mode = PublishMode.LinkedInApi);
public record ManualPublishRequest(string ExternalPostUrl, string? ExternalLinkedInPostId = null);
public record ReconcileRequest(bool DidPublishSucceed, string? ExternalPostUrl, string? ExternalLinkedInPostId, string? Notes);
