namespace DocumentIntelligence.API.Configurations;

public class BackgroundServiceOptionsSettings
{
    public int MaxConcurrentTasks { get; set; } = 1;
    public TimeSpan TaskDelay { get; set; }
   internal static bool IsSupportedTimeout(TimeSpan timeout) => timeout.TotalMilliseconds is >= 1 and <= 4294967294;

}