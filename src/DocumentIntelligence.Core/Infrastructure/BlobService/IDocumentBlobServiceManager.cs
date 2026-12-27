using Azure.Storage.Blobs;

namespace DocumentIntelligence.Core.Infrastructure.BlobService;

public interface IDocumentBlobServiceManager
{
    Task<BlobClient> GetBlobClientAsync(string blobName, CancellationToken cancellationToken);
}
