using DocumentIntelligence.UI.Models;

namespace DocumentIntelligence.UI.Services
{
    public interface IDocumentService
    {
        Task<UploadedDocumentResponse> UploadFileAsync(IFormFile file);
        Task<string> AskAsync(Guid documentId, string question);
    }
}