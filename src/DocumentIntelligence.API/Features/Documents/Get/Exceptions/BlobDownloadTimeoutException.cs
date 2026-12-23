namespace DocumentIntelligence.API.Features.Documents.Get.Exceptions;

public sealed class BlobDownloadTimeoutException(OperationCanceledException innerException)
    : TimeoutException("Blob storage did not start the download in time.", innerException);
