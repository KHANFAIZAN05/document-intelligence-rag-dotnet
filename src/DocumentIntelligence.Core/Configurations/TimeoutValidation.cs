namespace DocumentIntelligence.Core.Configurations;

/// <summary>
/// Shared validation helpers for configuration options bound at startup.
/// </summary>
public static class TimeoutValidation
{
    /// <summary>
    /// Ensures a timeout fits within the range accepted by <see cref="CancellationTokenSource"/>
    /// and <see cref="PeriodicTimer"/> (1 ms to ~49.7 days).
    /// </summary>
    public static bool IsSupportedTimeout(TimeSpan timeout) =>
        timeout.TotalMilliseconds is >= 1 and <= 4294967294;
}

