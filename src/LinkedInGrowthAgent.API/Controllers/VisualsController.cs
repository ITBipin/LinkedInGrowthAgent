using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Visuals;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.API.Controllers;

[Authorize]
public class VisualsController : ApiControllerBase
{
    private readonly IMediator _mediator;
    private readonly IBlobStorageService _blobStorage;

    public VisualsController(IMediator mediator, IBlobStorageService blobStorage)
    {
        _mediator = mediator;
        _blobStorage = blobStorage;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MediaAssetDto>>>> GetAll([FromQuery] Guid? postId = null, CancellationToken ct = default) =>
        OkResponse(await _mediator.Send(new GetVisualsQuery(postId), ct));

    [HttpPost("generate")]
    public async Task<ActionResult<ApiResponse<MediaAssetDto>>> Generate([FromBody] GenerateVisualCommand command, CancellationToken ct) =>
        OkResponse(await _mediator.Send(command, ct), "Visual generated");

    [HttpPost("upload")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<MediaAssetDto>>> Upload(
        [FromForm] Guid? postId,
        [FromForm] MediaAssetType assetType,
        IFormFile file,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new AppException("No file uploaded.", 400, "EMPTY_FILE");

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        var asset = await _mediator.Send(new UploadVisualCommand(postId, assetType, file.FileName, file.ContentType, ms.ToArray()), ct);
        return OkResponse(asset, "Visual uploaded");
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct) =>
        OkResponse(await _mediator.Send(new DeleteVisualCommand(id), ct), "Visual deleted");

    [AllowAnonymous]
    [HttpGet("files/{*blobPath}")]
    public async Task<IActionResult> ServeLocalBlob(string blobPath, CancellationToken ct)
    {
        var bytes = await _blobStorage.DownloadAsync(blobPath, ct);
        if (bytes is null) return NotFound();

        var ext = Path.GetExtension(blobPath).ToLowerInvariant();
        var contentType = ext switch
        {
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
        return File(bytes, contentType);
    }
}
