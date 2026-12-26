using System.IdentityModel.Tokens.Jwt;
using DocumentIntelligence.UI.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authentication.Cookies;
public class IndexModel : PageModel
{
    private readonly IDocumentService _documentService;

    public IndexModel(IDocumentService documentService)
    {
        _documentService = documentService;
    }

    [BindProperty]
    public IFormFile? File { get; set; }

    [BindProperty]
    public Guid? DocumentId { get; set; }

    [BindProperty]
    public string? FileName { get; set; }

    [BindProperty]
    public string Question { get; set; } = string.Empty;

    public string? Answer { get; set; }

    public string? Message { get; set; }

    public async Task<IActionResult> OnPostUploadAsync()
    {
        if (File == null || File.Length == 0)
        {
            Message = "Please select a file.";
            return Page();
        }

        try
        {
            var result = await _documentService.UploadFileAsync(File);
            DocumentId = result.DocumentId;
            FileName = File.FileName;
            Message = result.Message;
            return Page();
        }
        catch (UnauthorizedAccessException)
        {
            return ChallengeKeycloak();
        }
    }

    public async Task<IActionResult> OnPostAskAsync()
    {
        if (!DocumentId.HasValue || DocumentId == Guid.Empty)
        {
            Message = "Please upload a document first.";
            return Page();
        }

        if (string.IsNullOrWhiteSpace(Question))
        {
            Message = "Please enter a question.";
            return Page();
        }

        try
        {
            Answer = await _documentService.AskAsync(DocumentId.Value, Question);
            return Page();
        }
        catch (UnauthorizedAccessException)
        {
            return ChallengeKeycloak();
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