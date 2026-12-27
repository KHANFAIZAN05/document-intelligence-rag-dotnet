using System.Text.Json.Serialization;
using DocumentIntelligence.API.Configurations;
using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.API.Features.Documents;
using DocumentIntelligence.API.Features.Documents.Ask;
using DocumentIntelligence.API.Features.Documents.Get;
using DocumentIntelligence.API.Features.Documents.Status;
using DocumentIntelligence.API.Features.Documents.Upload;
using DocumentIntelligence.API.Infrastructure.Auth;
using DocumentIntelligence.API.Infrastructure.ExceptionHandling;
using DocumentIntelligence.API.Infrastructure.HealthChecks;
using DocumentIntelligence.API.Infrastructure.Logging;
using DocumentIntelligence.Core.Infrastructure.Observability;
using DocumentIntelligence.API.Infrastructure.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.AddSerilogLogging();

// Aspire service defaults: OpenTelemetry (traces/metrics/logs), service discovery, and liveness check.
builder.AddServiceDefaults(ApplicationTelemetry.SourceName);

builder.ConfigureUploadLimits();

var dbConnectionString = builder.Configuration.GetConnectionString("PostgreSQL");
if (string.IsNullOrWhiteSpace(dbConnectionString))
    throw new InvalidOperationException("ConnectionStrings:PostgreSQL is required.");

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services
    .AddValidatedOptions()
    .AddDocumentServices(dbConnectionString)
    .AddApiHealthChecks(builder.Configuration, dbConnectionString)
    .AddApiRateLimiting(builder.Configuration)
    .AddJwtAuthentication(builder.Configuration, builder.Environment)
    .AddExceptionHandler<GlobalExceptionHandler>()
    .AddProblemDetails()
    // Required because POST /api/documents binds IFormFile, which makes Minimal APIs attach
    // antiforgery metadata even when .DisableAntiforgery() is applied on the endpoint.
    .AddAntiforgery();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseApiRequestLogging();
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.UseRateLimiter();

app.MapUploadDocument();
app.MapGetDocument();
app.MapGetDocumentStatus();
app.MapAskDocument();
app.MapDefaultEndpoints();

app.Run();
