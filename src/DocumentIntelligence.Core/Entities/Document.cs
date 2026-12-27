namespace DocumentIntelligence.Core.Entities;

public sealed class Document
{
    public Guid Id { get; set; }

    public string OwnerId { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string BlobName { get; set; } = string.Empty;

    public long Size { get; set; }

    public DateTimeOffset UploadedAt { get; set; }

    public DateTimeOffset? ProcessingStartedAt { get; set; }

    public int AttemptCount { get; set; }

    public DocumentStatus Status { get; set; }
}

public enum DocumentStatus
{
    Uploaded,
    Processing,
    Completed,
    Failed
}
