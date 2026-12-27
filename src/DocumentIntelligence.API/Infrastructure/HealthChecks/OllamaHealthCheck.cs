using System.Net.Http.Json;
using System.Text.Json.Serialization;
using DocumentIntelligence.Core.Configurations;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Infrastructure.HealthChecks;

public sealed class OllamaHealthCheck(IHttpClientFactory httpClientFactory, IOptions<OllamaOptionsSettings> options)
    : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // Reuse the shared Ollama HttpClient with a short per-check timeout so readiness fails fast.
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(options.Value.HealthCheckRequestTimeout);

        try
        {
            var client = httpClientFactory.CreateClient("Ollama");

            var response = await client.GetAsync("api/tags", timeoutCts.Token);

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<OllamaModelsResponse>(timeoutCts.Token);

            var models = result?.Models?
                .Select(x => x.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
                ?? [];

            var requiredModels = new[]
            {
                options.Value.EmbeddingModel,
                options.Value.ChatModel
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
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested || cancellationToken.IsCancellationRequested)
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