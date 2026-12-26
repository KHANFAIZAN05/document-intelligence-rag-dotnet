using Azure.Storage.Blobs;
using DocumentIntelligence.API.Configurations;
using DocumentIntelligence.API.Features.Documents.Ask;
using DocumentIntelligence.API.Features.Documents.Chunking;
using DocumentIntelligence.API.Features.Documents.ExtractText;
using DocumentIntelligence.API.Features.Documents.Get;
using DocumentIntelligence.API.Features.Documents.Processing;
using DocumentIntelligence.API.Features.Documents.Upload;
using DocumentIntelligence.API.Infrastructure.AI;
using DocumentIntelligence.API.Infrastructure.BlobService;
using DocumentIntelligence.API.Infrastructure.ExceptionHandling;
using DocumentIntelligence.API.Infrastructure.HealthChecks;
using DocumentIntelligence.API.Infrastructure.Logging;
using DocumentIntelligence.API.Infrastructure.Observability;
using DocumentIntelligence.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.AddSerilogLogging();

var storageConnectionString = builder.Configuration["AzureStorage:ConnectionString"];

builder.Services.AddSingleton(new BlobServiceClient(storageConnectionString,
        new BlobClientOptions
        {
            Retry =
            {
                MaxRetries = 2,
                Delay = TimeSpan.FromMilliseconds(200),
                MaxDelay = TimeSpan.FromSeconds(1),
                NetworkTimeout = TimeSpan.FromSeconds(3)
            }
        }));

builder.Services.AddScoped<UploadDocumentValidator>();

builder.Services.AddScoped<UploadDocumentHandler>();

builder.Services.AddScoped<GetDocumentHandler>();

builder.Services.AddScoped<ExtractDocumentTextHandler>();

builder.Services.AddSingleton<DocumentTextChunkingService>();

builder.Services.AddScoped<OllamaEmbeddingService>();

builder.Services.AddScoped<DocumentProcessingHandler>();

builder.Services.AddSingleton<IDocumentBlobServiceManager, DocumentBlobServiceManager>();

builder.Services.AddHostedService<DocumentProcessingWorker>();

builder.Services.AddScoped<SemanticSearchHandler>();

builder.Services.AddScoped<OllamaChatService>();

builder.Services.AddScoped<AskDocumentHandler>();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter());
});

builder.Services.AddOptions<BlobUploadOptionsSettings>()
    .BindConfiguration("AzureStorage")
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.ConnectionString), "AzureStorage:ConnectionString is required.")
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.ContainerName), "AzureStorage:ContainerName is required.")
    .Validate(settings => settings.MaxFileSizeInBytes > 0, "AzureStorage:MaxFileSizeInBytes must be a positive number.")
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.SupportedFile), "AzureStorage:SupportedFile is required")
    .Validate(settings => BlobUploadOptionsSettings.IsSupportedTimeout(settings.UploadTimeout), "AzureStorage:UploadTimeout is required and must be a positive, supported timer duration.")
    .Validate(settings => BlobUploadOptionsSettings.IsSupportedTimeout(settings.DownloadTimeout), "AzureStorage:DownloadTimeout is required and must be a positive, supported timer duration.")
    .Validate(settings => BlobUploadOptionsSettings.IsSupportedTimeout(settings.CleanupTimeout), "AzureStorage:CleanupTimeout is required and must be a positive, supported timer duration.")
    .ValidateOnStart();

builder.Services.AddOptions<BackgroundServiceOptionsSettings>()
    .BindConfiguration("BackgroundServiceOptions")
    .Validate(settings => settings.MaxConcurrentTasks > 0, "BackgroundServiceOptions:MaxConcurrentTasks must be a positive number.")
    .Validate(settings => BackgroundServiceOptionsSettings.IsSupportedTimeout(settings.TaskDelay), "BackgroundServiceOptions:TaskDelay must be a positive duration.")
    .ValidateOnStart();

builder.Services.AddOptions<OllamaOptionsSettings>()
    .BindConfiguration("Ollama")
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.BaseUrl), "Ollama:BaseUrl is required.")
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.EmbeddingModel), "Ollama:EmbeddingModel is required.")
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.ChatModel), "Ollama:ChatModel is required.")
    .Validate(settings => settings.BatchSize > 0, "Ollama:BatchSize must be a positive number.")
    .Validate(settings => settings.EmbeddingDimensions > 0, "Ollama:EmbeddingDimensions must be a positive number.")
    .Validate(settings => OllamaOptionsSettings.IsSupportedTimeout(settings.Timeout), "Ollama:Timeout must be a positive, supported duration.")
    .ValidateOnStart();


builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddProblemDetails();

builder.Services.AddAntiforgery();

builder.Services.AddDbContext<DocumentDbContext>(options =>
{
    var dbConnectionString = builder.Configuration.GetConnectionString("PostgreSQL");
    options.UseNpgsql(dbConnectionString, npgsqlOptions => npgsqlOptions.UseVector());
});

builder.Services.AddHttpClient("Ollama",
    client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434/");
        client.Timeout = builder.Configuration.GetValue<TimeSpan>("Ollama:Timeout");
    });

builder.Services.AddHttpClient("OllamaHealth",
    client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434/");
        client.Timeout = TimeSpan.FromSeconds(3);
    });

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddNpgSql(builder.Configuration.GetConnectionString("PostgreSQL")!, name: "postgresql", tags: ["ready"])
    .AddCheck<BlobStorageHealthCheck>("azurite", tags: ["ready"])
    .AddCheck<OllamaHealthCheck>("ollama", failureStatus: HealthStatus.Unhealthy, tags: ["ready"], timeout: TimeSpan.FromSeconds(5));

builder.Services.AddObservability(builder.Configuration);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = "http://localhost:8080/realms/documentIntelligenceRealm";
        options.Audience = "documentIntelligence-api";           // matches "documentIntelligence-api" in your JWT's aud array
        options.MapInboundClaims = false;      // preserves "sub", "roles", "preferred_username"
        options.RequireHttpsMetadata = false;  // local HTTP dev only; set true in production

        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "preferred_username",
            RoleClaimType = "roles",
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });


builder.Services.AddAuthorizationBuilder()
    .AddPolicy("UserOnly", policy => policy.RequireRole("user"))
    .AddPolicy("AdminOnly", policy => policy.RequireRole("admin"))
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

builder.Services.AddAuthorization();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();

app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("CorrelationId", httpContext.Items["CorrelationId"]?.ToString());
            diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
        };
});

app.UseExceptionHandler();

app.UseAuthentication();

app.UseAuthorization();

app.UseAntiforgery();

app.MapUploadDocument();

app.MapGetDocument();

app.MapAskDocument();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            Status = report.Status.ToString()
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}).AllowAnonymous();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            Status = report.Status.ToString(),
            checks = report.Entries.Select(x => new
            {
                Name = x.Key,
                Status = x.Value.Status.ToString(),
                Description = x.Value.Description?.ToString()
            })
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}).AllowAnonymous();

app.Run();

