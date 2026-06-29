using Microsoft.EntityFrameworkCore;
using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Infrastructure;

public class RagDbContext : DbContext
{
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Chunk> Chunks => Set<Chunk>();
    public DbSet<Embedding> Embeddings => Set<Embedding>();

    public RagDbContext(DbContextOptions<RagDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<Document>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.Property(e => e.Title).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Source).HasMaxLength(1000);
            entity.Property(e => e.ContentType).HasMaxLength(100);
            entity.Property(e => e.TenantId).HasMaxLength(100);
            entity.Property(e => e.Tags).HasColumnType("jsonb");
            entity.HasIndex(e => e.TenantId);
            entity.HasIndex(e => e.CreatedAt);
        });

        modelBuilder.Entity<Chunk>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.Property(e => e.Section).HasMaxLength(500);
            entity.Property(e => e.EmbeddingVersion).HasMaxLength(50);
            entity.Property(e => e.Content).HasColumnType("text");
            entity.HasIndex(e => e.DocumentId);
            entity.HasIndex(e => e.EmbeddingVersion);
            entity.HasOne(e => e.Document)
                  .WithMany(d => d.Chunks)
                  .HasForeignKey(e => e.DocumentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Embedding>(entity =>
        {
            entity.HasKey(e => e.ChunkId);
            entity.Property(e => e.Vector).HasColumnType("vector(1536)");
            entity.HasOne(e => e.Chunk)
                  .WithOne(c => c.Embedding)
                  .HasForeignKey<Embedding>(e => e.ChunkId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
