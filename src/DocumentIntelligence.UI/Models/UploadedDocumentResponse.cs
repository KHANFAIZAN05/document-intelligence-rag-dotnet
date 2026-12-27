namespace DocumentIntelligence.UI.Models;

public sealed record UploadedDocumentResponse(Guid DocumentId, string Status, string Message);

public sealed record DocumentStatusResponse(
    Guid DocumentId,
    string FileName,
    string Status,
    DateTimeOffset UploadedAt,
    DateTimeOffset? ProcessingStartedAt);

public sealed record DocumentCitation(string CitationId, int PageNumber, int ChunkIndex);

public sealed record QuestionResponse(
    string Status,
    string Answer,
    IReadOnlyList<DocumentCitation>? Citations = null);
