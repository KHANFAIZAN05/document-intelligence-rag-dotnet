using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

/// <summary>
/// Shared .NET Aspire service defaults for DocumentIntelligence services:
/// OpenTelemetry (traces, metrics, logs), service discovery, and health check endpoints.
/// </summary>
public static class Extensions
{
    public static TBuilder AddServiceDefaults<TBuilder>(
        this TBuilder builder,
        params string[] additionalTracingSources)
        where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry(additionalTracingSources);

        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();

        // Apply service discovery to all named/typed HttpClients.
        // Resilience retries are intentionally NOT applied globally because the Ollama client
        // performs long-running LLM requests (up to 3 minutes) where short default timeouts would fail them.
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddServiceDiscovery();
        });

        return builder;
    }

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(
        this TBuilder builder,
        params string[] additionalTracingSources)
        where TBuilder : IHostApplicationBuilder
    {
        var serviceName = builder.Environment.ApplicationName;

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        var otel = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();
            })
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(serviceName)
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        // Exclude health probe requests from tracing to keep Aspire traces clean.
                        options.Filter = context =>
                            !context.Request.Path.StartsWithSegments("/health");
                    })
                    .AddHttpClientInstrumentation();

                foreach (var source in additionalTracingSources)
                {
                    if (!string.IsNullOrWhiteSpace(source))
                        tracing.AddSource(source);
                }
            });

        // Prefer Aspire's standard OTEL_EXPORTER_OTLP_ENDPOINT env var when launched from AppHost.
        var aspireOtlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var configOtlpEndpoint = builder.Configuration["OpenTelemetry:Endpoint"];

        if (!string.IsNullOrWhiteSpace(aspireOtlpEndpoint))
        {
            otel.UseOtlpExporter();
        }
        else if (!string.IsNullOrWhiteSpace(configOtlpEndpoint))
        {
            if (!Uri.TryCreate(configOtlpEndpoint, UriKind.Absolute, out var otlpUri))
                throw new InvalidOperationException("OpenTelemetry:Endpoint must be a valid absolute URI.");

            otel.UseOtlpExporter(OtlpExportProtocol.Grpc, otlpUri);
        }

        return builder;
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);

        return builder;
    }

    /// <summary>
    /// Maps <c>/health/live</c> (process-only) and <c>/health/ready</c> (external dependencies).
    /// </summary>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("live"),
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new
                {
                    Status = report.Status.ToString()
                }));
            }
        }).AllowAnonymous();

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new
                {
                    Status = report.Status.ToString(),
                    checks = report.Entries.Select(x => new
                    {
                        Name = x.Key,
                        Status = x.Value.Status.ToString(),
                        Description = x.Value.Description
                    })
                }));
            }
        }).AllowAnonymous();

        return app;
    }
}

