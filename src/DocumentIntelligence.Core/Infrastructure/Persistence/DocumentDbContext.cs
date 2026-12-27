using DocumentIntelligence.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Core.Infrastructure.Persistence;

public sealed class DocumentDbContext(DbContextOptions<DocumentDbContext> options) : DbContext(options)
{
    public const int EmbeddingDimensions = 768;

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentEmbedding> DocumentEmbeddings => Set<DocumentEmbedding>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<Document>(entity =>
        {
            entity.HasKey(d => d.Id);

            entity.Property(x => x.OwnerId)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.FileName)
                .HasMaxLength(255)
                .IsRequired();

            entity.Property(x => x.BlobName)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30);

            entity.HasIndex(x => x.OwnerId);

            entity.HasIndex(x => new { x.Status, x.UploadedAt });
        });


        modelBuilder.Entity<DocumentEmbedding>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Text)
                .IsRequired();

            entity.Property(x => x.Embedding)
                 .HasColumnType($"vector({EmbeddingDimensions})")
                 .IsRequired();

            entity.Property(x => x.EmbeddingModel)
                .HasMaxLength(100)
                .IsRequired();

            entity.HasOne<Document>()
                .WithMany()
                .HasForeignKey(x => x.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => new
            {
                x.DocumentId,
                x.EmbeddingModel,
                x.PageNumber,
                x.ChunkIndex
            }).IsUnique();

            entity.HasIndex(x => x.Embedding)
                .HasMethod("hnsw")
                .HasOperators("vector_cosine_ops");
        });
    }

}
