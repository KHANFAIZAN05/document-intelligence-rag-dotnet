using System.Text.Json;
using DocumentIntelligence.UI.Configurations;
using DocumentIntelligence.UI.Models;
using DocumentIntelligence.UI.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
public class IndexModel : PageModel
{
    private readonly IDocumentService _documentService;
    private readonly ILogger<IndexModel> _logger;

    public ApiClientOptionsSettings UiOptions { get; }
    public long MaxUploadSizeInBytes => UiOptions.MaxUploadSizeInBytes;

    public IndexModel(IDocumentService documentService, IOptions<ApiClientOptionsSettings> uiOptions, ILogger<IndexModel> logger)
    {
        _documentService = documentService;
        UiOptions = uiOptions.Value;
        _logger = logger;
    }

    [BindProperty]
    public IFormFile? UploadedFile { get; set; }

    [BindProperty]
    public Guid? DocumentId { get; set; }

    [BindProperty]
    public string? FileName { get; set; }

    [BindProperty]
    public string? DocumentStatus { get; set; }

    [BindProperty]
    public string Question { get; set; } = string.Empty;

    public string? Answer { get; set; }

    public IReadOnlyList<DocumentCitation> Citations { get; set; } = [];

    public string? Message { get; set; }

    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnPostUploadAsync()
    {
        if (UploadedFile == null || UploadedFile.Length == 0)
        {
            ErrorMessage = "Please select a file.";
            return Page();
        }

        if (UploadedFile.Length > MaxUploadSizeInBytes)
        {
            ErrorMessage = $"File must be between 1 byte and {FileSizeFormatter.Format(MaxUploadSizeInBytes)}.";
            return Page();
        }

        try
        {
            var result = await _documentService.UploadFileAsync(UploadedFile, HttpContext.RequestAborted);
            DocumentId = result.DocumentId;
            FileName = UploadedFile.FileName;
            DocumentStatus = result.Status;
            Message = result.Message;
            _logger.LogInformation("Uploaded document {DocumentId} ({FileName}, {Size} bytes). Status={Status}",
                result.DocumentId, UploadedFile.FileName, UploadedFile.Length, result.Status);
            return Page();
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogWarning("API returned 401 during upload; challenging Keycloak.");
            return ChallengeKeycloak();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Document upload failed: {Message}", ex.Message);
            ErrorMessage = ex.Message;
            return Page();
        }
        catch (TaskCanceledException ex) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Document upload timed out.");
            ErrorMessage = "The upload request timed out. Please try again.";
            return Page();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            _logger.LogError(ex, "Received an invalid response from the API during upload.");
            ErrorMessage = "Received an unexpected response from the server. Please try again.";
            return Page();
        }
    }

    public async Task<IActionResult> OnGetStatusAsync(Guid documentId)
    {
        if (documentId == Guid.Empty)
            return BadRequest(new { error = "Invalid document ID." });

        try
        {
            var status = await _documentService.GetStatusAsync(documentId, HttpContext.RequestAborted);
            return new JsonResult(status);
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogWarning("API returned 401 while checking status for {DocumentId}.", documentId);
            return Unauthorized();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("Status check failed for {DocumentId}: {Message}", documentId, ex.Message);
            return StatusCode((int)(ex.StatusCode ?? System.Net.HttpStatusCode.BadGateway), new { error = ex.Message });
        }
        catch (TaskCanceledException ex) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Status check timed out for {DocumentId}.", documentId);
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "The status request timed out." });
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            _logger.LogError(ex, "Received an invalid response while checking status for {DocumentId}.", documentId);
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Received an unexpected response from the server." });
        }
    }

    public async Task<IActionResult> OnPostAskAsync()
    {
        if (!DocumentId.HasValue || DocumentId == Guid.Empty)
        {
            ErrorMessage = "Please upload a document first.";
            return Page();
        }

        if (string.IsNullOrWhiteSpace(Question))
        {
            ErrorMessage = "Please enter a question.";
            return Page();
        }

        try
        {
            var response = await _documentService.AskAsync(DocumentId.Value, Question, HttpContext.RequestAborted);
            DocumentStatus = "Completed";
            Answer = response.Answer;
            Citations = response.Citations ?? [];
            _logger.LogInformation("Answered question for document {DocumentId}. Status={Status}, Citations={CitationCount}",
                DocumentId.Value, response.Status, Citations.Count);
            return Page();
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogWarning("API returned 401 during ask for {DocumentId}; challenging Keycloak.", DocumentId.Value);
            return ChallengeKeycloak();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Ask failed for document {DocumentId}: {Message}", DocumentId.Value, ex.Message);
            ErrorMessage = ex.Message;
            return Page();
        }
        catch (TaskCanceledException ex) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Ask request timed out for document {DocumentId}.", DocumentId.Value);
            ErrorMessage = "The request timed out while waiting for an answer. Please try again.";
            return Page();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            _logger.LogError(ex, "Received an invalid response from the API during ask for document {DocumentId}.", DocumentId.Value);
            ErrorMessage = "Received an unexpected response from the server. Please try again.";
            return Page();
        }
    }


    public IActionResult OnPostLogout() =>
       SignOut(
           new AuthenticationProperties { RedirectUri = Url.Page("/Index") ?? "/" },
           CookieAuthenticationDefaults.AuthenticationScheme,
           OpenIdConnectDefaults.AuthenticationScheme);

    private ChallengeResult ChallengeKeycloak() =>
        Challenge(
            new AuthenticationProperties { RedirectUri = Url.Page("/Index") ?? "/" },
            OpenIdConnectDefaults.AuthenticationScheme);

}