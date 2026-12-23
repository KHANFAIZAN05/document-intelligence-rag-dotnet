using DocumentIntelligence.API.Configurations;
using DocumentIntelligence.API.Features.Documents.Upload.Exceptions;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Features.Documents.Upload;

public sealed class UploadDocumentValidator(IOptions<BlobUploadOptionsSettings> settings)
{
    public async Task ValidateAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var maxFileSize = settings.Value.MaxFileSizeInBytes;

        if (file.Length == 0 || file.Length > maxFileSize)
        {
            throw new DocumentValidationException($"File must be between 1 byte and {maxFileSize} bytes.");
        }

        if (!Path.GetExtension(file.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new DocumentValidationException("Only PDF files are allowed.");
        }

        await using var stream = file.OpenReadStream();
        byte[] header = new byte[5];

        if (await stream.ReadAtLeastAsync(
             header,
             header.Length,
            throwOnEndOfStream: false,
            cancellationToken: cancellationToken) != header.Length || !header.AsSpan().SequenceEqual("%PDF-"u8))
        {
            throw new DocumentValidationException("Invalid PDF file.");
        }
    }
}
