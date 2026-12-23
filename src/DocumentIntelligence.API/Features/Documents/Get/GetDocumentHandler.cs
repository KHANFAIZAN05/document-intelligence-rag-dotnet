using Azure.Storage.Blobs.Models;
using DocumentIntelligence.API.Configurations;
using DocumentIntelligence.API.Features.Documents.Get.Exceptions;
using DocumentIntelligence.API.Infrastructure.BlobService;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Features.Documents.Get;

public sealed class GetDocumentHandler(ILogger<GetDocumentHandler> logger, IDocumentBlobServiceManager blobServiceManager,
    IOptions<BlobUploadOptionsSettings> settings)
{
    public async Task<Stream> HandleAsync(Guid documentId, CancellationToken cancellationToken)
    {
        using var downloadTimeoutCts = new CancellationTokenSource(settings.Value.DownloadTimeout);
        using var downloadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, downloadTimeoutCts.Token);
        try
        {
            logger.LogInformation("Attempting to download document {DocumentId} from blob storage", documentId);
            var supportedFile = await blobServiceManager.GetSupportedFileAsync(downloadCts.Token);
            var blobClient = await blobServiceManager.GetBlobClientAsync($"{documentId}{supportedFile}", downloadCts.Token);
            return await blobClient.OpenReadAsync(new BlobOpenReadOptions(false), downloadCts.Token);
        }
        catch (OperationCanceledException ex) when (downloadTimeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new BlobDownloadTimeoutException(ex);
        }
    }
}
