using Azure.Storage.Blobs.Models;
using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.API.Features.Documents.Get.Exceptions;
using DocumentIntelligence.Core.Infrastructure.BlobService;
using DocumentIntelligence.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Features.Documents.Get;

public sealed record DownloadedDocument(Stream Stream, string FileName);

public sealed class GetDocumentHandler(ILogger<GetDocumentHandler> logger, IDocumentBlobServiceManager blobServiceManager,
    DocumentDbContext dbContext, IOptions<BlobUploadOptionsSettings> settings)
{
    public async Task<DownloadedDocument> HandleAsync(Guid documentId, string ownerId, CancellationToken cancellationToken)
    {
        var document = await dbContext.Documents
            .AsNoTracking()
            .Where(x => x.Id == documentId && x.OwnerId == ownerId)
            .Select(x => new { x.BlobName, x.FileName })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Document not found.");

        using var downloadTimeoutCts = new CancellationTokenSource(settings.Value.DownloadTimeout);
        using var downloadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, downloadTimeoutCts.Token);
        try
        {
            logger.LogInformation("Attempting to download document {DocumentId} from blob storage", documentId);
            var blobClient = await blobServiceManager.GetBlobClientAsync(document.BlobName, downloadCts.Token);
            var stream = await blobClient.OpenReadAsync(new BlobOpenReadOptions(false), downloadCts.Token);
            return new DownloadedDocument(stream, document.FileName);
        }
        catch (OperationCanceledException ex) when (downloadTimeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new BlobDownloadTimeoutException(ex);
        }
    }
}
