using DocumentIntelligence.Core.Configurations;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DocumentIntelligence.API.Infrastructure.AI;

public sealed class OllamaChatService(
    IHttpClientFactory httpClientFactory,
    IOptions<OllamaOptionsSettings> configuration,
    ILogger<OllamaChatService> logger)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<T> GenerateStructuredAsync<T>(string systemPrompt, string userPrompt, CancellationToken cancellationToken)
    {
        var model = configuration.Value.ChatModel ?? throw new InvalidOperationException("Ollama chat model is not configured.");

        using var response = await httpClientFactory.CreateClient("Ollama").PostAsJsonAsync("api/chat", new
        {
            model,
            stream = false,
            format = "json",
            messages = new[]
                {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
                }
        }, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogError(
                "Ollama chat request failed. Model={Model}, StatusCode={StatusCode}, Body={ErrorBody}",
                model, (int)response.StatusCode, errorBody);
            response.EnsureSuccessStatusCode();
        }

        var result = await response.Content.ReadFromJsonAsync<OllamaChatResponse>(cancellationToken: cancellationToken);

        var content = result?.Message?.Content;

        if (string.IsNullOrWhiteSpace(content)) throw new InvalidOperationException("Ollama returned an empty response.");

        return JsonSerializer.Deserialize<T>(content, SerializerOptions)
            ?? throw new JsonException("Ollama returned invalid structured content.");
    }

    private sealed class OllamaChatResponse
    {
        [JsonPropertyName("message")]
        public OllamaMessage? Message { get; set; }
    }
    private sealed class OllamaMessage
    {
        [JsonPropertyName("content")]
        public string? Content { get; set; }
    }
}