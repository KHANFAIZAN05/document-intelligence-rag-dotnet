using DocumentIntelligence.UI.Models;
using System.Text;
using System.Text.Json;

namespace DocumentIntelligence.UI.Services;

public sealed class DocumentService : IDocumentService
{
    private readonly IHttpClientFactory _httpClientFactory;

    public DocumentService(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }
    public async Task<UploadedDocumentResponse> UploadFileAsync(IFormFile file)
    {
        using var httpClient = _httpClientFactory.CreateClient();

        using var content = new MultipartFormDataContent();

        using var stream = file.OpenReadStream();
        using var fileContent = new StreamContent(stream);

        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(file.ContentType ?? "application/octet-stream");

        content.Add(fileContent, "file", file.FileName);

        var response = await httpClient.PostAsync("https://localhost:7107/api/documents", content);

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<UploadedDocumentResponse>();
        return result ?? throw new Exception("Invalid API response.");

    }

    public async Task<string> AskAsync(Guid documentId, string question)
    {
        using var httpClient = _httpClientFactory.CreateClient();

        var request = new
        {
            Question = question
        };

        using var response = await httpClient.PostAsync($"https://localhost:7107/api/documents/{documentId}/ask",
            new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json"));

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<QuestionResponse>();
        return result?.Answer ?? throw new Exception("Invalid API response.");
    }
}
