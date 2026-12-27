namespace DocumentIntelligence.Core.Configurations;

/// <summary>
/// Settings for Azure Blob Storage / Azurite document uploads, downloads, and retries.
/// </summary>
public sealed class BlobUploadOptionsSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string ContainerName { get; set; } = string.Empty;
    public string SupportedFile { get; set; } = string.Empty;
    public long MaxFileSizeInBytes { get; set; }
    public long MultipartOverheadBytes { get; set; } = 1 * 1024 * 1024;
    public int StreamBufferSizeBytes { get; set; } = 81920;
    public TimeSpan UploadTimeout { get; set; }
    public TimeSpan DownloadTimeout { get; set; }
    public TimeSpan CleanupTimeout { get; set; }
    public int MaxRetries { get; set; } = 2;
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMilliseconds(200);
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromSeconds(1);
    public TimeSpan NetworkTimeout { get; set; } = TimeSpan.FromSeconds(3);
}
