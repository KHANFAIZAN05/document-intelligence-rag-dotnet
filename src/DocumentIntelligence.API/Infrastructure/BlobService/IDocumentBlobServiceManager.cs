using Azure.Storage.Blobs;

namespace DocumentIntelligence.API.Infrastructure.BlobService;

public interface IDocumentBlobServiceManager
{
    Task<BlobClient> GetBlobClientAsync(string blobName, CancellationToken cancellationToken);
    Task<string> GetSupportedFileAsync(CancellationToken cancellationToken);
}
