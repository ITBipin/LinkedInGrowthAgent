using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Analytics;
using LinkedInGrowthAgent.Application.Features.JobIntelligence;
using LinkedInGrowthAgent.Application.Features.LinkedIn;
using LinkedInGrowthAgent.Application.Features.Recommendations;
using LinkedInGrowthAgent.Application.Features.Settings;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.API.Controllers;

[Authorize]
public class AnalyticsController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public AnalyticsController(IMediator mediator) => _mediator = mediator;

    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<AnalyticsOverviewDto>>> GetOverview(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetAnalyticsOverviewQuery(), ct));

    [HttpGet("posts")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TopPostPerformanceDto>>>> GetPosts(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetPostAnalyticsQuery(), ct));

    [HttpGet("followers")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<FollowerTrendPointDto>>>> GetFollowers([FromQuery] int days = 90, CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new GetFollowerGrowthQuery(days), ct));

    [HttpPost("import")]
    public async Task<ActionResult<ApiResponse<int>>> ImportCsv([FromBody] ImportAnalyticsCsvCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "CSV metrics imported");

    [HttpPost("profile-snapshot")]
    public async Task<ActionResult<ApiResponse<FollowerTrendPointDto>>> RecordProfileSnapshot([FromBody] ManualProfileMetricInput input, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new RecordProfileMetricCommand(input), ct), "Profile metric snapshot recorded");

    [HttpPost("post-snapshot")]
    public async Task<ActionResult<ApiResponse<TopPostPerformanceDto>>> RecordPostSnapshot([FromBody] ManualPostMetricInput input, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new RecordPostMetricCommand(input), ct), "Post metric snapshot recorded");
}

[Authorize]
public class RecommendationsController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public RecommendationsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<GrowthRecommendationsDto>>> Get(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GenerateGrowthRecommendationsQuery(), ct));
}

[Authorize]
[Route("api/jobs")]
public class JobIntelligenceController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public JobIntelligenceController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<JobOpportunityDto>>>> GetAll(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetJobOpportunitiesQuery(), ct));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<JobOpportunityDto>>> CreateAndAnalyze([FromBody] CreateAndAnalyzeJobCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Job analyzed against profile skills");

    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<JobOpportunityDto>>> UpdateStatus(Guid id, [FromBody] UpdateJobStatusBody body, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new UpdateJobStatusCommand(id, body.Status, body.Notes), ct), "Job status updated");

    [HttpPost("{id:guid}/outreach")]
    public async Task<ActionResult<ApiResponse<JobOpportunityDto>>> GenerateOutreach(Guid id, [FromBody] OutreachBody? body, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GenerateOutreachDraftCommand(id, body?.RecruiterName), ct), "Recruiter outreach draft generated");
}

public record UpdateJobStatusBody(JobOpportunityStatus Status, string? Notes);
public record OutreachBody(string? RecruiterName);

[Authorize]
[Route("api/linkedin")]
public class LinkedInController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public LinkedInController(IMediator mediator) => _mediator = mediator;

    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<LinkedInStatusDto>>> GetStatus(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetLinkedInStatusQuery(), ct));

    [HttpGet("connect-url")]
    public async Task<ActionResult<ApiResponse<string>>> GetConnectUrl([FromQuery] string? state = null, CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new GetLinkedInAuthUrlQuery(state ?? Guid.NewGuid().ToString("N")), ct));

    [HttpPost("callback")]
    public async Task<ActionResult<ApiResponse<LinkedInStatusDto>>> CompleteCallback([FromBody] CompleteLinkedInCallbackCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "LinkedIn account connected");

    [HttpPost("disconnect")]
    public async Task<ActionResult<ApiResponse<bool>>> Disconnect(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new DisconnectLinkedInCommand(), ct), "LinkedIn disconnected");
}

[Authorize]
public class SettingsController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public SettingsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<SettingsOverviewDto>>> Get(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetSettingsQuery(), ct));

    [HttpPut]
    public async Task<ActionResult<ApiResponse<SettingsOverviewDto>>> Update([FromBody] UpdateSettingsCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Settings updated");

    [HttpGet("prompts")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PromptTemplateDto>>>> GetPrompts(CancellationToken ct) =>
        OkResponse(await _mediator.Send(new GetPromptTemplatesQuery(), ct));

    [HttpPut("prompts")]
    public async Task<ActionResult<ApiResponse<PromptTemplateDto>>> UpsertPrompt([FromBody] UpsertPromptTemplateCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Prompt template saved");

    [HttpPost("test-openai")]
    public async Task<ActionResult<ApiResponse<object>>> TestOpenAI(CancellationToken ct)
    {
        var (connected, message, deployment) = await _mediator.Send(new TestAzureOpenAIConnectionQuery(), ct);
        return OkResponse<object>(new { connected, message, deployment });
    }
}
