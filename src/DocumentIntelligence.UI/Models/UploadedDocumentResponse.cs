using System.Reflection.Metadata;

namespace DocumentIntelligence.UI.Models;

public sealed record UploadedDocumentResponse(Guid DocumentId, string Status, string Message);

public sealed record QuestionResponse(string Status, string Answer);
