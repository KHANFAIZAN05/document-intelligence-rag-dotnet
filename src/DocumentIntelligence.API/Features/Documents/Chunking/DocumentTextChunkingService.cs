using Microsoft.SemanticKernel.Text;

namespace DocumentIntelligence.API.Features.Documents.Chunking;

public sealed record DocumentChunk(Guid DocumentId, int PageNumber, int ChunkIndex, string Text);

public sealed class DocumentTextChunkingService
{
    public IReadOnlyList<DocumentChunk> ChunkPage(Guid documentId, int pageNumber, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

#pragma warning disable SKEXP0050 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        var lines = TextChunker.SplitPlainTextLines(text, maxTokensPerLine: 500);
#pragma warning restore SKEXP0050 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.


#pragma warning disable SKEXP0050 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        var paragraphs = TextChunker.SplitPlainTextParagraphs(lines, maxTokensPerParagraph: 500, overlapTokens: 50);
#pragma warning restore SKEXP0050 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

        return paragraphs.Select((chunk, index) =>
          {
              return new DocumentChunk(documentId, pageNumber, index, chunk);
          }).ToList();
    }
}
