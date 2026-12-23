using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using DocumentIntelligence.API.Configurations;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Infrastructure.BlobService;

public class DocumentBlobServiceManager(BlobServiceClient blobServiceClient, IOptions<BlobUploadOptionsSettings> settings)
    : IDocumentBlobServiceManager
{
    private BlobContainerClient GetBlobContainerClient() => blobServiceClient.GetBlobContainerClient(settings.Value.ContainerName);
    public async Task<BlobClient> GetBlobClientAsync(string blobName, CancellationToken cancellationToken)
    {
        var container = GetBlobContainerClient();
        await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        return container.GetBlobClient(blobName);
    }

    public async Task<string> GetSupportedFileAsync(CancellationToken cancellationToken)
    {
        var supportedFile = settings.Value.SupportedFile;
        if (string.IsNullOrWhiteSpace(supportedFile))
        {
            throw new InvalidOperationException("Supported file type is not configured.");
        }
        return supportedFile;
    }
}
