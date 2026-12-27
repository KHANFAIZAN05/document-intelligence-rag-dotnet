using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using DocumentIntelligence.Core.Configurations;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Core.Infrastructure.BlobService;

/// <summary>
/// Resolves <see cref="BlobClient"/> instances and ensures the private documents container exists once.
/// Lazy initialization avoids blocking app startup when Azurite/Blob Storage is temporarily unavailable,
/// and caches success so subsequent requests skip the extra HTTP round-trip.
/// </summary>
public sealed class DocumentBlobServiceManager(
    BlobServiceClient blobServiceClient,
    IOptions<BlobUploadOptionsSettings> settings) : IDocumentBlobServiceManager, IDisposable
{
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private volatile bool _containerEnsured;

    public async Task<BlobClient> GetBlobClientAsync(string blobName, CancellationToken cancellationToken)
    {
        var container = blobServiceClient.GetBlobContainerClient(settings.Value.ContainerName);

        if (!_containerEnsured)
        {
            await _initLock.WaitAsync(cancellationToken);
            try
            {
                if (!_containerEnsured)
                {
                    await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
                    _containerEnsured = true;
                }
            }
            finally
            {
                _initLock.Release();
            }
        }

        return container.GetBlobClient(blobName);
    }

    public void Dispose() => _initLock.Dispose();
}
