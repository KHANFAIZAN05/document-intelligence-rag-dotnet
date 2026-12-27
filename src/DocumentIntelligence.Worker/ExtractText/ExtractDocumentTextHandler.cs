using Azure.Storage.Blobs.Models;
using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.Core.Infrastructure.BlobService;
using DocumentIntelligence.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig;

namespace DocumentIntelligence.Worker.ExtractText;

public sealed record ExtractedPage(int PageNumber, string Text);

public sealed class ExtractDocumentTextHandler(
    IDocumentBlobServiceManager blobServiceManager,
    DocumentDbContext dbContext,
    IOptions<BlobUploadOptionsSettings> settings,
    ILogger<ExtractDocumentTextHandler> logger)
{
    public async Task<IReadOnlyList<ExtractedPage>> HandleAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var blobName = await dbContext.Documents
            .AsNoTracking()
            .Where(x => x.Id == documentId)
            .Select(x => x.BlobName)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException($"Document {documentId} not found.");

        using var downloadTimeoutCts = new CancellationTokenSource(settings.Value.DownloadTimeout);
        using var downloadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, downloadTimeoutCts.Token);

        await using var buffer = new MemoryStream();
        try
        {
            var blobClient = await blobServiceManager.GetBlobClientAsync(blobName, downloadCts.Token);
            await using var blobStream = await blobClient.OpenReadAsync(new BlobOpenReadOptions(false), downloadCts.Token);

            var maxBytes = settings.Value.MaxFileSizeInBytes;
            var chunk = new byte[settings.Value.StreamBufferSizeBytes];
            int bytesRead;

            while ((bytesRead = await blobStream.ReadAsync(chunk, downloadCts.Token)) > 0)
            {
                if (buffer.Length + bytesRead > maxBytes)
                    throw new InvalidOperationException($"Blob {blobName} exceeds configured max file size ({maxBytes} bytes).");

                buffer.Write(chunk, 0, bytesRead);
            }
        }
        catch (OperationCanceledException ex) when (downloadTimeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Blob storage did not start the download in time.", ex);
        }

        buffer.Position = 0;

        using var pdfDocument = PdfDocument.Open(buffer);

        var pages = new List<ExtractedPage>();

        foreach (var page in pdfDocument.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();

            pages.Add(new ExtractedPage(page.Number, page.Text));
        }

        logger.LogInformation("Extracted text from {PageCount} pages of document {DocumentId}.", pages.Count, documentId);
        return pages.AsReadOnly();
    }
}
