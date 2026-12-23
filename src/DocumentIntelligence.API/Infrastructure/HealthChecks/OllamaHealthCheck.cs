using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DocumentIntelligence.API.Infrastructure.HealthChecks;

public sealed class OllamaHealthCheck(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = httpClientFactory.CreateClient("OllamaHealth");

            var response = await client.GetAsync("api/tags", cancellationToken);

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<OllamaModelsResponse>(cancellationToken);

            var models = result?.Models?
                .Select(x => x.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
                ?? [];

            var requiredModels = new[]
            {
                configuration["Ollama:EmbeddingModel"]?? "nomic-embed-text:latest",

                configuration["Ollama:ChatModel"] ?? "llama3.2:latest"
            };

            var missingModels = requiredModels
                .Where(model => !models.Contains(model))
                .ToArray();

            if (missingModels.Length > 0)
            {
                return HealthCheckResult.Unhealthy($"Missing Ollama models: {string.Join(", ", missingModels)}");
            }
            return HealthCheckResult.Healthy("Ollama is available and required models are installed.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Ollama health check timed out.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Ollama is unavailable.", ex);
        }
    }

    private sealed class OllamaModelsResponse
    {
        [JsonPropertyName("models")]
        public List<OllamaModel>? Models { get; set; }
    }

    private sealed class OllamaModel
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
    }
}