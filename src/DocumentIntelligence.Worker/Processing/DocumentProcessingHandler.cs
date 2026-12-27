using DocumentIntelligence.Core.Configurations;
using DocumentIntelligence.Core.Entities;
using DocumentIntelligence.Worker.Chunking;
using DocumentIntelligence.Worker.ExtractText;
using DocumentIntelligence.Core.Infrastructure.AI;
using DocumentIntelligence.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector;

namespace DocumentIntelligence.Worker.Processing;

/// <summary>
/// Extracts text per page, chunks it, generates embeddings in bounded parallel batches,
/// and persists <see cref="DocumentEmbedding"/> rows idempotently.
/// </summary>
public sealed class DocumentProcessingHandler(
    ILogger<DocumentProcessingHandler> logger,
    ExtractDocumentTextHandler extractDocumentTextHandler,
    DocumentTextChunkingService chunkingService,
    OllamaEmbeddingService embeddingService,
    DocumentDbContext dbContext,
    IOptions<OllamaOptionsSettings> modelSettings)
{
    public async Task ProcessAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var batchSize = modelSettings.Value.BatchSize;
        var maxConcurrentEmbeddings = modelSettings.Value.MaxConcurrentEmbeddings;
        var embeddingModel = modelSettings.Value.EmbeddingModel;

        // Text extraction stays sequential per document because PdfPig reads a single MemoryStream
        // quickly in memory; parallelism happens across documents in DocumentProcessingWorker.
        var pages = await extractDocumentTextHandler.HandleAsync(documentId, cancellationToken);

        // Load already-persisted chunk keys so retries resume without re-embedding completed chunks.
        var existingChunks = await dbContext.DocumentEmbeddings
            .AsNoTracking()
            .Where(x => x.DocumentId == documentId && x.EmbeddingModel == embeddingModel)
            .Select(x => new { x.PageNumber, x.ChunkIndex })
            .ToListAsync(cancellationToken);

        var existingKeys = existingChunks
            .Select(x => (x.PageNumber, x.ChunkIndex))
            .ToHashSet();

        var generatedCount = 0;
        var skippedCount = 0;
        var pendingChunks = new List<DocumentChunk>();

        foreach (var page in pages)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var chunks = chunkingService.ChunkPage(documentId, page.PageNumber, page.Text);
            generatedCount += chunks.Count;

            foreach (var chunk in chunks)
            {
                if (!existingKeys.Add((chunk.PageNumber, chunk.ChunkIndex)))
                {
                    skippedCount++;
                    continue;
                }

                pendingChunks.Add(chunk);
            }
        }

        var persistedCount = 0;

        // Generate embeddings concurrently inside each batch (Ollama calls are I/O-bound),
        // then write to EF Core DbContext sequentially outside Parallel.ForAsync because DbContext is not thread-safe.
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxConcurrentEmbeddings,
            CancellationToken = cancellationToken
        };

        for (var offset = 0; offset < pendingChunks.Count; offset += batchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var count = Math.Min(batchSize, pendingChunks.Count - offset);
            var embeddings = new Vector[count];

            await Parallel.ForAsync(0, count, parallelOptions, async (i, ct) =>
            {
                embeddings[i] = await embeddingService.GenerateAsync(pendingChunks[offset + i].Text, ct);
            });

            for (var i = 0; i < count; i++)
            {
                var chunk = pendingChunks[offset + i];
                dbContext.DocumentEmbeddings.Add(new DocumentEmbedding
                {
                    Id = Guid.NewGuid(),
                    DocumentId = documentId,
                    PageNumber = chunk.PageNumber,
                    ChunkIndex = chunk.ChunkIndex,
                    Text = chunk.Text,
                    Embedding = embeddings[i],
                    EmbeddingModel = embeddingModel
                });
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            dbContext.ChangeTracker.Clear();

            persistedCount += count;
            logger.LogInformation(
                "Embedding batch persisted. DocumentId={DocumentId}, BatchSize={BatchSize}, TotalPersisted={PersistedCount}, MaxConcurrentEmbeddings={MaxConcurrentEmbeddings}",
                documentId,
                count,
                persistedCount,
                maxConcurrentEmbeddings);
        }

        logger.LogInformation(
            "Document embedding processing finished. DocumentId={DocumentId}, Generated={Generated}, Persisted={Persisted}, Skipped={Skipped}",
            documentId,
            generatedCount,
            persistedCount,
            skippedCount);
    }
}