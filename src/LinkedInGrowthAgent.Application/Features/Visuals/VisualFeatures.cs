using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Features.Visuals;

public record MediaAssetDto(
    Guid Id,
    Guid? PostId,
    MediaAssetType AssetType,
    string FileName,
    string ContentType,
    long SizeBytes,
    string PublicUrl,
    string PromptUsed,
    string? SvgSource,
    DateTime CreatedAtUtc);

public record GenerateVisualCommand(
    Guid? PostId,
    MediaAssetType AssetType,
    string Title,
    string Prompt,
    IReadOnlyList<string>? DiagramNodes = null,
    IReadOnlyList<string>? DiagramEdges = null,
    bool PreferDeterministicDiagram = true) : IRequest<MediaAssetDto>;

public record UploadVisualCommand(
    Guid? PostId,
    MediaAssetType AssetType,
    string FileName,
    string ContentType,
    byte[] ContentBytes) : IRequest<MediaAssetDto>;

public record GetVisualsQuery(Guid? PostId = null) : IRequest<IReadOnlyList<MediaAssetDto>>;
public record DeleteVisualCommand(Guid AssetId) : IRequest<bool>;

public static class VisualMapper
{
    public static MediaAssetDto Map(MediaAsset m) => new(
        m.Id, m.PostId, m.AssetType, m.FileName, m.ContentType, m.SizeBytes,
        m.PublicUrl, m.PromptUsed, m.SvgSource, m.CreatedAtUtc);
}

public class VisualHandlers :
    IRequestHandler<GenerateVisualCommand, MediaAssetDto>,
    IRequestHandler<UploadVisualCommand, MediaAssetDto>,
    IRequestHandler<GetVisualsQuery, IReadOnlyList<MediaAssetDto>>,
    IRequestHandler<DeleteVisualCommand, bool>
{
    private static readonly HashSet<string> AllowedUploadTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png", "image/jpeg", "image/webp", "image/svg+xml"
    };

    private const long MaxUploadSizeBytes = 10 * 1024 * 1024; // 10 MB

    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IImageGenerator _imageGenerator;
    private readonly IBlobStorageService _blobStorage;
    private readonly IAuditService _audit;

    public VisualHandlers(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IImageGenerator imageGenerator,
        IBlobStorageService blobStorage,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _imageGenerator = imageGenerator;
        _blobStorage = blobStorage;
        _audit = audit;
    }

    public async Task<MediaAssetDto> Handle(GenerateVisualCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var result = await _imageGenerator.GenerateAsync(new ImageGenerationRequest(
            request.Prompt,
            request.AssetType,
            request.Title,
            request.DiagramNodes?.ToArray(),
            request.DiagramEdges?.ToArray(),
            request.PreferDeterministicDiagram), cancellationToken);

        var fileName = $"visual-{Guid.NewGuid():N}.{result.FileExtension.TrimStart('.')}";
        var (blobPath, publicUrl) = await _blobStorage.UploadAsync(
            userId.ToString(), fileName, result.ContentBytes, result.ContentType, cancellationToken);

        var asset = new MediaAsset
        {
            UserId = userId,
            PostId = request.PostId,
            AssetType = request.AssetType,
            FileName = fileName,
            ContentType = result.ContentType,
            SizeBytes = result.ContentBytes.LongLength,
            BlobPath = blobPath,
            PublicUrl = publicUrl,
            PromptUsed = request.Prompt,
            SvgSource = result.SvgSource,
            MetadataJson = JsonSerializer.Serialize(new
            {
                result.IsDeterministic,
                result.ProviderName,
                request.Title
            })
        };

        _db.MediaAssets.Add(asset);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "MediaAsset", asset.Id.ToString(), "VisualGenerated",
            new { asset.AssetType, asset.FileName, result.ProviderName }, cancellationToken);

        return VisualMapper.Map(asset);
    }

    public async Task<MediaAssetDto> Handle(UploadVisualCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        if (!AllowedUploadTypes.Contains(request.ContentType))
            throw new AppException("Unsupported image type. Allowed: PNG, JPEG, WEBP, SVG.", 400, "INVALID_FILE_TYPE");

        if (request.ContentBytes.Length == 0 || request.ContentBytes.LongLength > MaxUploadSizeBytes)
            throw new AppException("File size must be between 1 byte and 10 MB.", 400, "INVALID_FILE_SIZE");

        var safeName = Path.GetFileName(request.FileName);
        var (blobPath, publicUrl) = await _blobStorage.UploadAsync(
            userId.ToString(), $"{Guid.NewGuid():N}-{safeName}", request.ContentBytes, request.ContentType, cancellationToken);

        var asset = new MediaAsset
        {
            UserId = userId,
            PostId = request.PostId,
            AssetType = request.AssetType,
            FileName = safeName,
            ContentType = request.ContentType,
            SizeBytes = request.ContentBytes.LongLength,
            BlobPath = blobPath,
            PublicUrl = publicUrl,
            PromptUsed = "Manual user upload",
            MetadataJson = "{}"
        };

        _db.MediaAssets.Add(asset);
        await _db.SaveChangesAsync(cancellationToken);
        return VisualMapper.Map(asset);
    }

    public async Task<IReadOnlyList<MediaAssetDto>> Handle(GetVisualsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var query = _db.MediaAssets.Where(m => m.UserId == userId && !m.IsDeleted);
        if (request.PostId.HasValue)
            query = query.Where(m => m.PostId == request.PostId.Value);

        var list = await query.OrderByDescending(m => m.CreatedAtUtc).ToListAsync(cancellationToken);
        return list.Select(VisualMapper.Map).ToList();
    }

    public async Task<bool> Handle(DeleteVisualCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var asset = await _db.MediaAssets.FirstOrDefaultAsync(m => m.Id == request.AssetId && m.UserId == userId && !m.IsDeleted, cancellationToken)
            ?? throw new AppException("Media asset not found.", 404, "NOT_FOUND");

        asset.IsDeleted = true;
        asset.DeletedAtUtc = DateTime.UtcNow;
        await _blobStorage.DeleteAsync(asset.BlobPath, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
