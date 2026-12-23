namespace DocumentIntelligence.API.Entities;

public sealed class Document
{
    public Guid Id { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string BlobName { get; set; } = string.Empty;

    public long Size { get; set; }

    public DateTimeOffset UploadedAt { get; set; }

    public DocumentStatus Status { get; set; }
}

public enum DocumentStatus
{
    Uploaded,
    Processing,
    Completed,
    Failed
}
