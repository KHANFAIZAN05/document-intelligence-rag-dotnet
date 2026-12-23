namespace DocumentIntelligence.API.Features.Documents.Upload.Exceptions;

public sealed class BlobUploadTimeoutException(OperationCanceledException innerException)
    : TimeoutException("Blob storage did not complete the upload in time.", innerException);