using System.Diagnostics;

namespace DocumentIntelligence.API.Infrastructure.Observability;

public static class ApplicationTelemetry
{
    public const string SourceName = "DocumentIntelligence";
    public static readonly ActivitySource ActivitySource = new(SourceName);
}