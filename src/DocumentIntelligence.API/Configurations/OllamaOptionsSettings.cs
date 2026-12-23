namespace DocumentIntelligence.API.Configurations;

public sealed class OllamaOptionsSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string EmbeddingModel { get; set; } = string.Empty;
    public string ChatModel { get; set; } = string.Empty;
    public int EmbeddingDimensions { get; set; }
    public int BatchSize { get; set; }
    public TimeSpan Timeout { get; set; }
    internal static bool IsSupportedTimeout(TimeSpan timeout) => timeout.TotalMilliseconds is >= 1 and <= 4294967294;

}