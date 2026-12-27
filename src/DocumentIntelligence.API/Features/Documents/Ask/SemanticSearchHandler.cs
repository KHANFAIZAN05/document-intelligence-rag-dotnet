using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.Core.Infrastructure.AI;
using DocumentIntelligence.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector.EntityFrameworkCore;

namespace DocumentIntelligence.API.Features.Documents.Ask;

public sealed record RetrievedChunk(int PageNumber, int ChunkIndex, string Text, double Distance);

public sealed class SemanticSearchHandler(
    DocumentDbContext dbContext,
    IOptions<OllamaOptionsSettings> ollamaSettings,
    IOptions<DocumentProcessingOptionsSettings> processingSettings,
    OllamaEmbeddingService embeddingService)
{
    public async Task<IReadOnlyList<RetrievedChunk>> SearchAsync(
        Guid documentId,
        string question,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);

        var queryEmbedding = await embeddingService.GenerateAsync(question, cancellationToken);

        return await dbContext.DocumentEmbeddings
            .AsNoTracking()
            .Where(x => x.DocumentId == documentId && x.EmbeddingModel == ollamaSettings.Value.EmbeddingModel)
            .OrderBy(x => x.Embedding.CosineDistance(queryEmbedding))
            .Select(x => new RetrievedChunk(
                x.PageNumber,
                x.ChunkIndex,
                x.Text,
                x.Embedding.CosineDistance(queryEmbedding)))
            .Take(processingSettings.Value.TopKResults)
            .ToListAsync(cancellationToken);
    }
}
