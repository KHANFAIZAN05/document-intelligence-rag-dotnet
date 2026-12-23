namespace DocumentIntelligence.API.Configurations;

public sealed class BlobUploadOptionsSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string ContainerName { get; set; } = string.Empty;
    public string SupportedFile { get; set; } = string.Empty;
    public long MaxFileSizeInBytes { get; set; }
    public TimeSpan UploadTimeout { get; set; }
    public TimeSpan DownloadTimeout { get; set; }
    public TimeSpan CleanupTimeout { get; set; }
    internal static bool IsSupportedTimeout(TimeSpan timeout) => timeout.TotalMilliseconds is >= 1 and <= 4294967294;
}
