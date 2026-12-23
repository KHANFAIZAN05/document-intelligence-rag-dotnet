using DocumentIntelligence.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.API.Infrastructure.Persistence;

public sealed class DocumentDbContext(DbContextOptions<DocumentDbContext> options) : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentEmbedding> DocumentEmbeddings => Set<DocumentEmbedding>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Document>(entity =>
        {
            entity.HasKey(d => d.Id);

            entity.Property(x => x.FileName)
                .HasMaxLength(255)
                .IsRequired();

            entity.Property(x => x.BlobName)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30);
        });


        modelBuilder.Entity<DocumentEmbedding>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Text)
                .IsRequired();

            entity.Property(x => x.Embedding)
                 .HasColumnType("vector(768)")
                 .IsRequired();

            entity.Property(x => x.EmbeddingModel)
                .HasMaxLength(100)
                .IsRequired();

            entity.HasIndex(x => new
            {
                x.DocumentId,
                x.PageNumber,
                x.ChunkIndex
            }).IsUnique();
        });
    }

}
