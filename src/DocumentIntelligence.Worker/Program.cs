using DocumentIntelligence.Core;
using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.Core.Infrastructure.Observability;
using DocumentIntelligence.Worker.Chunking;
using DocumentIntelligence.Worker.ExtractText;
using DocumentIntelligence.Worker.Processing;
using Microsoft.Extensions.Hosting;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

// Clear default console/debug providers so Serilog doesn't duplicate lines when forwarding to OpenTelemetry.
builder.Logging.ClearProviders();
builder.Services.AddSerilog((services, configuration) =>
{
    configuration.ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext();
}, writeToProviders: true);

// Aspire service defaults: OpenTelemetry (traces/metrics/logs) and service discovery.
builder.AddServiceDefaults(ApplicationTelemetry.SourceName);

var dbConnectionString = builder.Configuration.GetConnectionString("PostgreSQL");
if (string.IsNullOrWhiteSpace(dbConnectionString))
    throw new InvalidOperationException("ConnectionStrings:PostgreSQL is required.");

builder.Services
    .AddCoreOptions()
    .AddCoreInfrastructure(dbConnectionString);

builder.Services.AddOptions<BackgroundServiceOptionsSettings>()
    .BindConfiguration("BackgroundServiceOptions")
    .Validate(s => s.MaxConcurrentTasks > 0, "BackgroundServiceOptions:MaxConcurrentTasks must be a positive number.")
    .Validate(s => TimeoutValidation.IsSupportedTimeout(s.TaskDelay), "BackgroundServiceOptions:TaskDelay must be a positive duration.")
    .Validate(s => TimeoutValidation.IsSupportedTimeout(s.ProcessingLeaseTimeout), "BackgroundServiceOptions:ProcessingLeaseTimeout must be a positive duration.")
    .Validate(s => s.MaxProcessingAttempts > 0, "BackgroundServiceOptions:MaxProcessingAttempts must be a positive number.")
    .ValidateOnStart();

builder.Services.AddSingleton<DocumentTextChunkingService>();
builder.Services.AddScoped<ExtractDocumentTextHandler>();
builder.Services.AddScoped<DocumentProcessingHandler>();
builder.Services.AddHostedService<DocumentProcessingWorker>();

var host = builder.Build();
host.Run();

