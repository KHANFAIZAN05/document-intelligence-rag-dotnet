using DocumentIntelligence.API.Configurations;
using DocumentIntelligence.API.Infrastructure.AI;
using DocumentIntelligence.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector.EntityFrameworkCore;

namespace DocumentIntelligence.API.Features.Documents.Ask;

public sealed record RetrievedChunk(int PageNumber, int ChunkIndex, string Text, double Distance);
public sealed class SemanticSearchHandler(DocumentDbContext dbContext, IOptions<OllamaOptionsSettings> settings,
    OllamaEmbeddingService embeddingService)
{
    public async Task<IReadOnlyList<RetrievedChunk>> SearchAsync(Guid documentId, string question,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);

        // 1. Generate the question embedding.
        var queryEmbedding = await embeddingService.GenerateAsync(question, cancellationToken);

        // 2. Retrieve the five nearest document chunks.
        return await dbContext.DocumentEmbeddings
            .AsNoTracking()
            .Where(x => x.DocumentId == documentId && x.EmbeddingModel == settings.Value.EmbeddingModel)
            .OrderBy(x =>
                x.Embedding.CosineDistance(queryEmbedding))
            .Select(x => new RetrievedChunk(
                x.PageNumber,
                x.ChunkIndex,
                x.Text,
                x.Embedding.CosineDistance(queryEmbedding)))
            .Take(5)
            .ToListAsync(cancellationToken);
    }
}
