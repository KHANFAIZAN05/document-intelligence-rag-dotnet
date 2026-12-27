namespace DocumentIntelligence.Core.Configurations;

/// <summary>
/// Settings for the local/remote Ollama embedding and chat server.
/// </summary>
public sealed class OllamaOptionsSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string EmbeddingModel { get; set; } = string.Empty;
    public string ChatModel { get; set; } = string.Empty;

    /// <summary>Must match <c>DocumentDbContext.EmbeddingDimensions</c> and the pgvector column size.</summary>
    public int EmbeddingDimensions { get; set; }

    /// <summary>Number of chunk embeddings persisted per database batch.</summary>
    public int BatchSize { get; set; }

    /// <summary>
    /// Maximum number of concurrent embedding requests per document batch.
    /// Tune to match your Ollama server's <c>OLLAMA_NUM_PARALLEL</c> setting.
    /// </summary>
    public int MaxConcurrentEmbeddings { get; set; } = 2;

    public TimeSpan Timeout { get; set; }
    public TimeSpan HealthCheckRequestTimeout { get; set; } = TimeSpan.FromSeconds(3);
    public TimeSpan HealthCheckTimeout { get; set; } = TimeSpan.FromSeconds(5);
}
