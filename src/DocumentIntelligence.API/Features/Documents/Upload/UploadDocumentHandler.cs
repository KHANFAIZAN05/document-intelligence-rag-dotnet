using Azure.Storage.Blobs;
using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.Core.Entities;
using DocumentIntelligence.API.Features.Documents.Upload.Exceptions;
using DocumentIntelligence.Core.Infrastructure.BlobService;
using DocumentIntelligence.Core.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Features.Documents.Upload;

public sealed class UploadDocumentHandler(ILogger<UploadDocumentHandler> logger, IDocumentBlobServiceManager blobServiceManager,
    DocumentDbContext dbContext, IOptions<BlobUploadOptionsSettings> settings)
{
    public async Task<Guid> HandleAsync(Stream stream, string fileName, long fileSize, string ownerId, CancellationToken cancellationToken)
    {
        var documentId = Guid.NewGuid();
        var blobName = $"{documentId}{settings.Value.SupportedFile}";
        BlobClient blobClient;
        using var uploadTimeoutCts = new CancellationTokenSource(settings.Value.UploadTimeout);
        using var uploadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, uploadTimeoutCts.Token);
        try
        {
            blobClient = await blobServiceManager.GetBlobClientAsync(blobName, uploadCts.Token);

            await blobClient.UploadAsync(stream, uploadCts.Token);

            logger.LogInformation("Document {DocumentId} uploaded to blob storage successfully", documentId);
        }
        catch (OperationCanceledException ex) when (uploadTimeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Blob upload timed out for document {DocumentId}", documentId);
            throw new BlobUploadTimeoutException(ex);
        }

        var document = new Document
        {
            Id = documentId,
            OwnerId = ownerId,
            FileName = fileName,
            BlobName = blobName,
            Size = fileSize,
            UploadedAt = DateTimeOffset.UtcNow,
            Status = DocumentStatus.Uploaded
        };

        try
        {
            dbContext.Documents.Add(document);

            // Use a dedicated timeout so a client disconnect after blob upload completes
            // does not cancel persistence and trigger unnecessary compensating deletion.
            using var persistenceCts = new CancellationTokenSource(settings.Value.CleanupTimeout);
            await dbContext.SaveChangesAsync(persistenceCts.Token);

            logger.LogInformation("Document {DocumentId} persisted to database successfully", documentId);
        }
        catch
        {
            logger.LogInformation("Database persistence failed; attempting blob cleanup for document {DocumentId}", documentId);

            using var cleanupCts = new CancellationTokenSource(settings.Value.CleanupTimeout);

            try
            {
                var result = await blobClient.DeleteIfExistsAsync(cancellationToken: cleanupCts.Token);

                logger.LogInformation("Blob cleanup result for {DocumentId}: {Deleted}", documentId, result);
            }
            catch (Exception cleanupEx)
            {
                logger.LogError(cleanupEx, "Blob cleanup failed for document {DocumentId}", documentId);
            }
            throw;
        }
        return documentId;
    }
}
