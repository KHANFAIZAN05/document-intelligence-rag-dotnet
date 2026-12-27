namespace DocumentIntelligence.UI.Services;

/// <summary>
/// Formats byte limits consistently across middleware, page models, and views.
/// </summary>
public static class FileSizeFormatter
{
    public static string Format(long bytes) =>
        bytes % (1024 * 1024) == 0
            ? $"{bytes / (1024 * 1024)} MB"
            : $"{bytes} bytes";
}

