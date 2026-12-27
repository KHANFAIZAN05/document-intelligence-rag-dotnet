using DocumentIntelligence.UI.Models;

namespace DocumentIntelligence.UI.Services
{
    public interface IDocumentService
    {
        Task<UploadedDocumentResponse> UploadFileAsync(IFormFile file, CancellationToken cancellationToken = default);
        Task<DocumentStatusResponse> GetStatusAsync(Guid documentId, CancellationToken cancellationToken = default);
        Task<QuestionResponse> AskAsync(Guid documentId, string question, CancellationToken cancellationToken = default);
    }
}