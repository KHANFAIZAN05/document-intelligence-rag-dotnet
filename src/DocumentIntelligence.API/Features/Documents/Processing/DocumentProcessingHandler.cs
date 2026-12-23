using DocumentIntelligence.API.Configurations;
using DocumentIntelligence.API.Entities;
using DocumentIntelligence.API.Features.Documents.Chunking;
using DocumentIntelligence.API.Features.Documents.ExtractText;
using DocumentIntelligence.API.Infrastructure.AI;
using DocumentIntelligence.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.API.Features.Documents.Processing;

public sealed class DocumentProcessingHandler(ILogger<DocumentProcessingHandler> logger, ExtractDocumentTextHandler extractDocumentTextHandler,
    DocumentTextChunkingService chunkingService, OllamaEmbeddingService embeddingService, DocumentDbContext dbContext,
    IOptions<OllamaOptionsSettings> modelSettings
    )
{
    public async Task ProcessAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var batchSize = modelSettings.Value.BatchSize;

        var embeddingModel = modelSettings.Value.EmbeddingModel;

        var pages = await extractDocumentTextHandler.HandleAsync(documentId, cancellationToken);

        if (pages is null)
            throw new InvalidOperationException("Document not found.");

        // Load existing chunk identifiers for this document.
        var existingChunks = await dbContext.DocumentEmbeddings
            .AsNoTracking()
            .Where(x => x.DocumentId == documentId)
            .Select(x => new
            {
                x.PageNumber,
                x.ChunkIndex
            })
            .ToListAsync(cancellationToken);

        var existingKeys = existingChunks
            .Select(x => (x.PageNumber, x.ChunkIndex))
            .ToHashSet();

        var generatedCount = 0;
        var skippedCount = 0;
        var persistedCount = 0;
        var pendingCount = 0;

        foreach (var page in pages)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var chunks = chunkingService.ChunkPage(documentId, page.PageNumber, page.Text);

            generatedCount += chunks.Count;

            foreach (var chunk in chunks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var key = (chunk.PageNumber, chunk.ChunkIndex);

                if (existingKeys.Contains(key))
                {
                    skippedCount++;
                    continue;
                }

                var embedding = await embeddingService.GenerateAsync(chunk.Text, cancellationToken);

                dbContext.DocumentEmbeddings.Add(new DocumentEmbedding
                {
                    Id = Guid.NewGuid(),
                    DocumentId = documentId,
                    PageNumber = chunk.PageNumber,
                    ChunkIndex = chunk.ChunkIndex,
                    Text = chunk.Text,
                    Embedding = embedding,
                    EmbeddingModel = embeddingModel
                });

                existingKeys.Add(key);
                pendingCount++;

                if (pendingCount >= batchSize)
                {
                    await dbContext.SaveChangesAsync(cancellationToken);

                    persistedCount += pendingCount;
                    dbContext.ChangeTracker.Clear();

                    pendingCount = 0;
                    logger.LogInformation("Embedding batch persisted. DocumentId={DocumentId}, TotalPersisted={PersistedCount}", documentId, persistedCount);
                }
            }
        }

        // Persist the final incomplete batch.
        if (pendingCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            persistedCount += pendingCount;

            dbContext.ChangeTracker.Clear();
        }
        logger.LogInformation("Document embedding processing finished. DocumentId={DocumentId}, Generated={Generated}, Persisted={Persisted}, Skipped={Skipped}",
            documentId, generatedCount, persistedCount, skippedCount);
    }
}