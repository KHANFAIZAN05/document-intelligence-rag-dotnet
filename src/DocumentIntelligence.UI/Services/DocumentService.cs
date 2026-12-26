using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DocumentIntelligence.UI.Models;

namespace DocumentIntelligence.UI.Services;

public sealed class DocumentService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration) : IDocumentService
{
    public async Task<UploadedDocumentResponse> UploadFileAsync(IFormFile file)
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

        using var response = await httpClient.PostAsync(BuildUrl("/api/documents"), content);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("DocumentIntelligence API returned 401 Unauthorized.");

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<UploadedDocumentResponse>();
        return result ?? throw new InvalidOperationException("Invalid API response.");
    }

    public async Task<string> AskAsync(Guid documentId, string question)
    {
        var httpClient = httpClientFactory.CreateClient("DocumentIntelligenceApi");

        var request = new { Question = question };
        using var requestContent = new StringContent(
            JsonSerializer.Serialize(request),
            Encoding.UTF8,
            "application/json");

        using var response = await httpClient.PostAsync(
            BuildUrl($"/api/documents/{documentId}/ask"),
            requestContent);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new UnauthorizedAccessException("DocumentIntelligence API returned 401 Unauthorized.");

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<QuestionResponse>();
        return result?.Answer ?? throw new InvalidOperationException("Invalid API response.");
    }

    private string BuildUrl(string relativePath)
    {
        var baseUrl = configuration["DocumentIntelligenceApi:BaseUrl"]?.TrimEnd('/');
        return string.IsNullOrWhiteSpace(baseUrl)
            ? relativePath.TrimStart('/')
            : $"{baseUrl}{relativePath}";
    }
}