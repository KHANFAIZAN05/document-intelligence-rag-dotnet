using DocumentIntelligence.Core.Configurations;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DocumentIntelligence.API.Infrastructure.HealthChecks;

public static class HealthCheckExtensions
{
    /// <summary>
    /// Registers readiness checks for PostgreSQL, Blob Storage/Azurite, and Ollama (+ required models).
    /// The liveness (<c>self</c>) check is registered by <c>AddServiceDefaults()</c>.
    /// </summary>
    public static IServiceCollection AddApiHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration,
        string dbConnectionString)
    {
        var ollamaOptions = configuration.GetSection("Ollama").Get<OllamaOptionsSettings>()
            ?? new OllamaOptionsSettings();

        services.AddHealthChecks()
            .AddNpgSql(dbConnectionString, name: "postgresql", tags: ["ready"])
            .AddCheck<BlobStorageHealthCheck>("azurite", tags: ["ready"])
            .AddCheck<OllamaHealthCheck>(
                "ollama",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"],
                timeout: ollamaOptions.HealthCheckTimeout);

        return services;
    }
}
