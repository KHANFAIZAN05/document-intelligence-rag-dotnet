namespace DocumentIntelligence.API.Configurations;

/// <summary>
/// Settings for fixed-window API rate limiting policies.
/// </summary>
public sealed class RateLimitingOptionsSettings
{
    public int UploadPermitLimit { get; set; } = 10;
    public TimeSpan UploadWindow { get; set; } = TimeSpan.FromMinutes(1);
    public int AskPermitLimit { get; set; } = 30;
    public TimeSpan AskWindow { get; set; } = TimeSpan.FromMinutes(1);
    public int QueueLimit { get; set; }
}

