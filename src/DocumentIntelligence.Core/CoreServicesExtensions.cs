using Azure.Storage.Blobs;
using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.Core.Infrastructure.AI;
using DocumentIntelligence.Core.Infrastructure.BlobService;
using DocumentIntelligence.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Core;

public static class CoreServicesExtensions
{
    /// <summary>
    /// Binds and validates shared Blob Storage, Ollama, and document-processing options on startup.
    /// </summary>
    public static IServiceCollection AddCoreOptions(this IServiceCollection services)
    {
        services.AddOptions<BlobUploadOptionsSettings>()
            .BindConfiguration("AzureStorage")
            .Validate(s => !string.IsNullOrWhiteSpace(s.ConnectionString), "AzureStorage:ConnectionString is required.")
            .Validate(s => !string.IsNullOrWhiteSpace(s.ContainerName), "AzureStorage:ContainerName is required.")
            .Validate(s => s.MaxFileSizeInBytes > 0, "AzureStorage:MaxFileSizeInBytes must be a positive number.")
            .Validate(s => s.MultipartOverheadBytes >= 0, "AzureStorage:MultipartOverheadBytes must be non-negative.")
            .Validate(s => s.StreamBufferSizeBytes > 0, "AzureStorage:StreamBufferSizeBytes must be a positive number.")
            .Validate(s => !string.IsNullOrWhiteSpace(s.SupportedFile), "AzureStorage:SupportedFile is required.")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.UploadTimeout), "AzureStorage:UploadTimeout must be a positive, supported duration.")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.DownloadTimeout), "AzureStorage:DownloadTimeout must be a positive, supported duration.")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.CleanupTimeout), "AzureStorage:CleanupTimeout must be a positive, supported duration.")
            .Validate(s => s.MaxRetries >= 0, "AzureStorage:MaxRetries must be non-negative.")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.RetryDelay), "AzureStorage:RetryDelay must be a positive duration.")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.RetryMaxDelay), "AzureStorage:RetryMaxDelay must be a positive duration.")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.NetworkTimeout), "AzureStorage:NetworkTimeout must be a positive duration.")
            .ValidateOnStart();

        services.AddOptions<OllamaOptionsSettings>()
            .BindConfiguration("Ollama")
            .Validate(s => Uri.TryCreate(s.BaseUrl, UriKind.Absolute, out _), "Ollama:BaseUrl must be a valid absolute URI.")
            .Validate(s => !string.IsNullOrWhiteSpace(s.EmbeddingModel), "Ollama:EmbeddingModel is required.")
            .Validate(s => !string.IsNullOrWhiteSpace(s.ChatModel), "Ollama:ChatModel is required.")
            .Validate(s => s.BatchSize > 0, "Ollama:BatchSize must be a positive number.")
            .Validate(s => s.MaxConcurrentEmbeddings > 0, "Ollama:MaxConcurrentEmbeddings must be a positive number.")
            .Validate(s => s.EmbeddingDimensions == DocumentDbContext.EmbeddingDimensions,
                $"Ollama:EmbeddingDimensions must match database schema ({DocumentDbContext.EmbeddingDimensions}).")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.Timeout), "Ollama:Timeout must be a positive, supported duration.")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.HealthCheckRequestTimeout), "Ollama:HealthCheckRequestTimeout must be a positive duration.")
            .Validate(s => TimeoutValidation.IsSupportedTimeout(s.HealthCheckTimeout), "Ollama:HealthCheckTimeout must be a positive duration.")
            .ValidateOnStart();

        services.AddOptions<DocumentProcessingOptionsSettings>()
            .BindConfiguration("DocumentProcessing")
            .Validate(s => s.MaxTokensPerLine > 0, "DocumentProcessing:MaxTokensPerLine must be positive.")
            .Validate(s => s.MaxTokensPerParagraph > 0, "DocumentProcessing:MaxTokensPerParagraph must be positive.")
            .Validate(s => s.OverlapTokens >= 0 && s.OverlapTokens < s.MaxTokensPerParagraph,
                "DocumentProcessing:OverlapTokens must be non-negative and less than MaxTokensPerParagraph.")
            .Validate(s => s.TopKResults > 0, "DocumentProcessing:TopKResults must be positive.")
            .Validate(s => s.MaxQuestionLength > 0, "DocumentProcessing:MaxQuestionLength must be positive.")
            .ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Registers shared infrastructure used by both the API and the background worker:
    /// PostgreSQL + pgvector DbContext, Blob Storage client/manager, and Ollama embedding client.
    /// </summary>
    public static IServiceCollection AddCoreInfrastructure(
        this IServiceCollection services,
        string dbConnectionString)
    {
        services.AddDbContext<DocumentDbContext>(options =>
        {
            options.UseNpgsql(dbConnectionString, npgsqlOptions => npgsqlOptions.UseVector());
        });

        services.AddSingleton(sp =>
        {
            var blobSettings = sp.GetRequiredService<IOptions<BlobUploadOptionsSettings>>().Value;
            return new BlobServiceClient(blobSettings.ConnectionString, new BlobClientOptions
            {
                Retry =
                {
                    MaxRetries = blobSettings.MaxRetries,
                    Delay = blobSettings.RetryDelay,
                    MaxDelay = blobSettings.RetryMaxDelay,
                    NetworkTimeout = blobSettings.NetworkTimeout
                }
            });
        });

        // Shared Ollama HTTP client; health checks apply a shorter per-request CancellationToken timeout.
        services.AddHttpClient("Ollama", (sp, client) =>
        {
            var ollama = sp.GetRequiredService<IOptions<OllamaOptionsSettings>>().Value;
            client.BaseAddress = new Uri(ollama.BaseUrl);
            client.Timeout = ollama.Timeout;
        });

        services.AddSingleton<IDocumentBlobServiceManager, DocumentBlobServiceManager>();
        services.AddScoped<OllamaEmbeddingService>();

        return services;
    }
}

