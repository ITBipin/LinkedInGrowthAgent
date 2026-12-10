using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Infrastructure.Options;

namespace LinkedInGrowthAgent.Infrastructure.Storage;

public class BlobStorageService : IBlobStorageService
{
    private readonly AzureBlobOptions _options;
    private readonly ILogger<BlobStorageService> _logger;

    public BlobStorageService(IOptions<AzureBlobOptions> options, ILogger<BlobStorageService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    private bool UseAzure => !string.IsNullOrWhiteSpace(_options.ConnectionString);

    public async Task<(string BlobPath, string PublicUrl)> UploadAsync(
        string containerFolder,
        string fileName,
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var blobPath = $"{containerFolder.Trim('/')}/{fileName}".Replace("\\", "/");

        if (UseAzure)
        {
            var container = new BlobContainerClient(_options.ConnectionString, _options.ContainerName);
            await container.CreateIfNotExistsAsync(PublicAccessType.Blob, cancellationToken: cancellationToken);
            var blobClient = container.GetBlobClient(blobPath);
            using var ms = new MemoryStream(content);
            await blobClient.UploadAsync(ms, new BlobHttpHeaders { ContentType = contentType }, cancellationToken: cancellationToken);
            return (blobPath, blobClient.Uri.ToString());
        }

        // Local filesystem fallback for development
        var root = Path.GetFullPath(string.IsNullOrWhiteSpace(_options.LocalFallbackPath) ? "local-blobs" : _options.LocalFallbackPath);
        var fullPath = Path.Combine(root, blobPath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, content, cancellationToken);

        _logger.LogDebug("Stored blob locally at {FullPath}", fullPath);
        return (blobPath, $"/api/visuals/files/{blobPath}");
    }

    public async Task<byte[]?> DownloadAsync(string blobPath, CancellationToken cancellationToken = default)
    {
        if (UseAzure)
        {
            var container = new BlobContainerClient(_options.ConnectionString, _options.ContainerName);
            var blobClient = container.GetBlobClient(blobPath);
            if (!await blobClient.ExistsAsync(cancellationToken)) return null;
            using var ms = new MemoryStream();
            await blobClient.DownloadToAsync(ms, cancellationToken);
            return ms.ToArray();
        }

        var root = Path.GetFullPath(string.IsNullOrWhiteSpace(_options.LocalFallbackPath) ? "local-blobs" : _options.LocalFallbackPath);
        var fullPath = Path.Combine(root, blobPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath)) return null;
        return await File.ReadAllBytesAsync(fullPath, cancellationToken);
    }

    public async Task DeleteAsync(string blobPath, CancellationToken cancellationToken = default)
    {
        if (UseAzure)
        {
            var container = new BlobContainerClient(_options.ConnectionString, _options.ContainerName);
            var blobClient = container.GetBlobClient(blobPath);
            await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
            return;
        }

        var root = Path.GetFullPath(string.IsNullOrWhiteSpace(_options.LocalFallbackPath) ? "local-blobs" : _options.LocalFallbackPath);
        var fullPath = Path.Combine(root, blobPath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(fullPath)) File.Delete(fullPath);
    }
}
