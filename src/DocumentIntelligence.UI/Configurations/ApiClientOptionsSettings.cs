namespace DocumentIntelligence.UI.Configurations;

/// <summary>
/// Settings for the API client, upload limits, status polling, and toast UI behavior.
/// </summary>
public sealed class ApiClientOptionsSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(3.5);
    public long MaxUploadSizeInBytes { get; set; } = 10 * 1024 * 1024;
    public long MultipartOverheadBytes { get; set; } = 1 * 1024 * 1024;
    public int StatusPollInitialDelayMs { get; set; } = 2000;
    public int StatusPollIntervalMs { get; set; } = 3000;
    public int StatusPollErrorRetryMs { get; set; } = 5000;
    public int ToastAutoHideMs { get; set; } = 4000;
}

