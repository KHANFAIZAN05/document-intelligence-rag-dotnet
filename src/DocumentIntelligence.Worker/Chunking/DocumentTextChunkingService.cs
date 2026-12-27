using DocumentIntelligence.Core.Configurations;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel.Text;

namespace DocumentIntelligence.Worker.Chunking;

public sealed record DocumentChunk(Guid DocumentId, int PageNumber, int ChunkIndex, string Text);

public sealed class DocumentTextChunkingService(IOptions<DocumentProcessingOptionsSettings> options)
{
    public IReadOnlyList<DocumentChunk> ChunkPage(Guid documentId, int pageNumber, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        var settings = options.Value;

#pragma warning disable SKEXP0050 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        var lines = TextChunker.SplitPlainTextLines(text, maxTokensPerLine: settings.MaxTokensPerLine);
        var paragraphs = TextChunker.SplitPlainTextParagraphs(
            lines,
            maxTokensPerParagraph: settings.MaxTokensPerParagraph,
            overlapTokens: settings.OverlapTokens);
#pragma warning restore SKEXP0050

        return paragraphs
            .Select((chunk, index) => new DocumentChunk(documentId, pageNumber, index, chunk))
            .ToList();
    }
}
