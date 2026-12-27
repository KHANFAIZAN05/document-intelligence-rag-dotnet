using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DocumentIntelligence.UI.Models;

namespace DocumentIntelligence.UI.Services;

public sealed class DocumentService(
    IHttpClientFactory httpClientFactory) : IDocumentService
{
    public async Task<UploadedDocumentResponse> UploadFileAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var httpClient = httpClientFactory.CreateClient("DocumentIntelligenceApi");

        using var content = new MultipartFormDataContent();
        using var stream = file.OpenReadStream();
        using var fileContent = new StreamContent(stream);

        fileContent.Headers.ContentType =
            MediaTypeHeaderValue.TryParse(file.ContentType, out var mediaType)
                ? mediaType
                : new MediaTypeHeaderValue("application/octet-stream");

        content.Add(fileContent, "file", file.FileName);

        using var response = await httpClient.PostAsync("api/documents", content, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("DocumentIntelligence API returned 401 Unauthorized.");

        await EnsureSuccessOrThrowAsync(response, cancellationToken);

        var result = await response.Content.ReadFromJsonAsync<UploadedDocumentResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Invalid API response.");
    }

    public async Task<DocumentStatusResponse> GetStatusAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var httpClient = httpClientFactory.CreateClient("DocumentIntelligenceApi");

        using var response = await httpClient.GetAsync($"api/documents/{documentId}/status", cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("DocumentIntelligence API returned 401 Unauthorized.");

        await EnsureSuccessOrThrowAsync(response, cancellationToken);

        var result = await response.Content.ReadFromJsonAsync<DocumentStatusResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Invalid API response.");
    }

    public async Task<QuestionResponse> AskAsync(Guid documentId, string question, CancellationToken cancellationToken = default)
    {
        var httpClient = httpClientFactory.CreateClient("DocumentIntelligenceApi");

        var request = new { Question = question };
        using var requestContent = new StringContent(
            JsonSerializer.Serialize(request),
            Encoding.UTF8,
            "application/json");

        using var response = await httpClient.PostAsync(
            $"api/documents/{documentId}/ask",
            requestContent,
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("DocumentIntelligence API returned 401 Unauthorized.");

        await EnsureSuccessOrThrowAsync(response, cancellationToken);

        var result = await response.Content.ReadFromJsonAsync<QuestionResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Invalid API response.");
    }

    private static async Task EnsureSuccessOrThrowAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var errorMessage = await TryReadErrorMessageAsync(response, cancellationToken);
        throw new HttpRequestException(errorMessage, null, response.StatusCode);
    }

    /// <summary>
    /// Extracts the user-facing message from an API RFC 7807 <c>ProblemDetails</c> response.
    /// </summary>
    private static async Task<string> TryReadErrorMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;

                if (root.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(detail.GetString()))
                {
                    return detail.GetString()!;
                }

                if (root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(title.GetString()))
                {
                    return title.GetString()!;
                }
            }
        }
        catch (JsonException)
        {
            // Non-JSON response body; fall back to HTTP status summary.
        }

        return $"The API request failed ({(int)response.StatusCode} {response.ReasonPhrase}).";
    }
}