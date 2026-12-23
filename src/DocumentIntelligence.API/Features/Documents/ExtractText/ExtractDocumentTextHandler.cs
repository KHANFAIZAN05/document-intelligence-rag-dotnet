using Azure.Storage.Blobs.Models;
using DocumentIntelligence.API.Infrastructure.BlobService;
using UglyToad.PdfPig;

namespace DocumentIntelligence.API.Features.Documents.ExtractText;

public sealed record ExtractedPage(int PageNumber, string Text);

public sealed class ExtractDocumentTextHandler(IDocumentBlobServiceManager blobServiceManager, ILogger<ExtractDocumentTextHandler> logger)
{
    public async Task<IReadOnlyList<ExtractedPage>> HandleAsync(Guid documentBlobName, CancellationToken cancellationToken)
    {
        var supportedFile = await blobServiceManager.GetSupportedFileAsync(cancellationToken);

        var BlobName = $"{documentBlobName}{supportedFile}";

        var blobClient = await blobServiceManager.GetBlobClientAsync(BlobName, cancellationToken);

        await using var stream = await blobClient.OpenReadAsync(new BlobOpenReadOptions(false), cancellationToken);

        using var pdfDocument = PdfDocument.Open(stream);

        var pages = new List<ExtractedPage>();

        foreach (var page in pdfDocument.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();

            pages.Add(new ExtractedPage(page.Number, page.Text));
        }
        logger.LogInformation("Extracted text from {PageCount} pages of document {DocumentId}.", pages.Count, documentBlobName);
        return pages.AsReadOnly();
    }
}
