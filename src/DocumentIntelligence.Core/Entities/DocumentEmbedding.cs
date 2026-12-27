using Pgvector;

namespace DocumentIntelligence.Core.Entities;

public sealed class DocumentEmbedding
{
    public Guid Id { get; set; }

    public Guid DocumentId { get; set; }

    public int PageNumber { get; set; }

    public int ChunkIndex { get; set; }

    public string Text { get; set; } = string.Empty;

    public Vector Embedding { get; set; } = null!;

    public string EmbeddingModel { get; set; } = string.Empty;
}