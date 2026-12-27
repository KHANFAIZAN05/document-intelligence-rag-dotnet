using System.Net.Http.Json;
using System.Text.Json.Serialization;
using DocumentIntelligence.Core.Configurations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pgvector;

namespace DocumentIntelligence.Core.Infrastructure.AI;

public sealed class OllamaEmbeddingService(
    IHttpClientFactory httpClientFactory,
    IOptions<OllamaOptionsSettings> modelSettings,
    ILogger<OllamaEmbeddingService> logger)
{
    public async Task<Vector> GenerateAsync(string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("embedding input cannot be empty.", nameof(text));

        var model = modelSettings.Value.EmbeddingModel ?? throw new InvalidOperationException("Ollama embedding model is not configured.");

        var expectedDimensions = modelSettings.Value.EmbeddingDimensions;

        var client = httpClientFactory.CreateClient("Ollama");

        using var response = await client.PostAsJsonAsync("api/embed", new
        {
            model,
            input = text,
            truncate = false
        }, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogError(
                "Ollama embed request failed. Model={Model}, StatusCode={StatusCode}, Body={ErrorBody}",
                model, (int)response.StatusCode, errorBody);
            response.EnsureSuccessStatusCode();
        }

        var result = await response.Content.ReadFromJsonAsync<OllamaEmbeddingResponse>(cancellationToken: cancellationToken);

        var embedding = result?.Embeddings?.FirstOrDefault() ?? throw new InvalidOperationException("Ollama returned no embedding.");

        if (embedding.Length != expectedDimensions)
            throw new InvalidOperationException($"Expected {expectedDimensions} dimensions, " + $"but received {embedding.Length}.");

        return new Vector(embedding);
    }
    private sealed class OllamaEmbeddingResponse
    {
        [JsonPropertyName("embeddings")]
        public float[][]? Embeddings { get; set; }
    }
}


