using DocumentIntelligence.API.Configurations;
using Microsoft.Extensions.Options;
using Pgvector;
using System.Text.Json.Serialization;

namespace DocumentIntelligence.API.Infrastructure.AI;

public sealed class OllamaEmbeddingService(IHttpClientFactory httpClientFactory, IOptions<OllamaOptionsSettings> modelSettings)
{
    public async Task<Vector> GenerateAsync(string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("embedding input cannot be empty.", nameof(text));

        var model = modelSettings.Value.EmbeddingModel ?? throw new InvalidOperationException("Ollama embedding model is not configured.");

        var expectedDimensions = modelSettings.Value.EmbeddingDimensions;

        var client = httpClientFactory.CreateClient("Ollama");

        using var response = await client.PostAsJsonAsync($"{modelSettings.Value.BaseUrl}/api/embed", new
        {
            model,
            input = text,
            truncate = false
        }, cancellationToken);

        response.EnsureSuccessStatusCode();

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


