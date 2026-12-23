using DocumentIntelligence.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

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

    public async Task OnPostUploadAsync()
    {
        if (File == null || File.Length == 0)
        {
            Message = "Please select a file.";
            return;
        }

        var result = await _documentService.UploadFileAsync(File);

        DocumentId = result.DocumentId;
        FileName = File.FileName;
        Message = result.Message;
    }

    public async Task OnPostAskAsync()
    {
        if (!DocumentId.HasValue || DocumentId == Guid.Empty)
        {
            Message = "Please upload a document first.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Question))
        {
            Message = "Please enter a question.";
            return;
        }

        Answer = await _documentService.AskAsync(
            DocumentId.Value, Question);
    }
}