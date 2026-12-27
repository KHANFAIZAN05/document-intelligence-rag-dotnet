namespace DocumentIntelligence.Core.Configurations;

/// <summary>
/// Settings for the background document-indexing worker.
/// </summary>
public sealed class BackgroundServiceOptionsSettings
{
    /// <summary>
    /// Maximum number of documents processed concurrently by a single API instance.
    /// Keep low (1–2) for local Ollama; scale higher when backed by multi-GPU/remote inference.
    /// </summary>
    public int MaxConcurrentTasks { get; set; } = 1;

    /// <summary>Interval between database polling cycles.</summary>
    public TimeSpan TaskDelay { get; set; }

    /// <summary>
    /// How long a document may remain in <c>Processing</c> before it is treated as stale
    /// (for example, after a process crash) and eligible to be reclaimed.
    /// </summary>
    public TimeSpan ProcessingLeaseTimeout { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Maximum number of claim attempts before a stale document is marked <c>Failed</c>.</summary>
    public int MaxProcessingAttempts { get; set; } = 3;
}