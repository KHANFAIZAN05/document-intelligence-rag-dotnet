namespace DocumentIntelligence.API.Features.Documents.Ask;

public enum AnswerStatus
{
    Answered,
    InsufficientEvidence
}

public sealed record RagModelResponse(AnswerStatus Status, string Answer, List<string> CitationIds);

public sealed record DocumentCitation(string CitationId, int PageNumber, int ChunkIndex);

public sealed record AskDocumentResult(Guid DocumentId, AnswerStatus Status, string Answer, IReadOnlyList<DocumentCitation> Citations);