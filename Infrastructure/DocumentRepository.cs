using Microsoft.EntityFrameworkCore;
using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Infrastructure;

public class DocumentRepository : IDocumentRepository
{
    private readonly RagDbContext _db;
    private readonly ILogger<DocumentRepository> _log;

    public DocumentRepository(RagDbContext db, ILogger<DocumentRepository> log)
    {
        _db = db;
        _log = log;
    }

    public async Task<Document> CreateDocumentAsync(Document document, CancellationToken ct = default)
    {
        _db.Documents.Add(document);
        await _db.SaveChangesAsync(ct);
        _log.LogInformation("Created document {Id} '{Title}'", document.Id, document.Title);
        return document;
    }

    public async Task<Document?> GetDocumentAsync(Guid id, CancellationToken ct = default) =>
        await _db.Documents.Include(d => d.Chunks).FirstOrDefaultAsync(d => d.Id == id, ct);

    public async Task<List<DocumentSummary>> ListDocumentsAsync(string? tenantId = null, int skip = 0, int take = 20, CancellationToken ct = default)
    {
        var query = _db.Documents.AsQueryable();
        if (tenantId != null) query = query.Where(d => d.TenantId == tenantId);
        return await query.OrderByDescending(d => d.CreatedAt)
            .Skip(skip).Take(take)
            .Select(d => new DocumentSummary
            {
                Id = d.Id,
                Title = d.Title,
                Source = d.Source,
                ContentType = d.ContentType,
                ChunkCount = d.Chunks.Count,
                CreatedAt = d.CreatedAt
            }).ToListAsync(ct);
    }

    public async Task<int> CountDocumentsAsync(string? tenantId = null, CancellationToken ct = default)
    {
        var query = _db.Documents.AsQueryable();
        if (tenantId != null) query = query.Where(d => d.TenantId == tenantId);
        return await query.CountAsync(ct);
    }

    public async Task DeleteDocumentAsync(Guid id, CancellationToken ct = default)
    {
        var doc = await _db.Documents.FindAsync([id], ct);
        if (doc != null) { _db.Documents.Remove(doc); await _db.SaveChangesAsync(ct); }
    }

    public async Task SaveChunkAsync(Chunk chunk, CancellationToken ct = default)
    {
        _db.Chunks.Add(chunk);
        await _db.SaveChangesAsync(ct);
    }

    public async Task SaveChunksAsync(IEnumerable<Chunk> chunks, CancellationToken ct = default)
    {
        _db.Chunks.AddRange(chunks);
        await _db.SaveChangesAsync(ct);
    }

    public async Task SaveEmbeddingAsync(Guid chunkId, float[] vector, CancellationToken ct = default)
    {
        var existing = await _db.Embeddings.FindAsync([chunkId], ct);
        if (existing != null) existing.Vector = vector;
        else _db.Embeddings.Add(new Embedding { ChunkId = chunkId, Vector = vector });
        await _db.SaveChangesAsync(ct);
    }

    public async Task SaveEmbeddingsAsync(IEnumerable<(Guid ChunkId, float[] Vector)> embeddings, CancellationToken ct = default)
    {
        foreach (var (chunkId, vector) in embeddings)
        {
            var existing = await _db.Embeddings.FindAsync([chunkId], ct);
            if (existing != null) existing.Vector = vector;
            else _db.Embeddings.Add(new Embedding { ChunkId = chunkId, Vector = vector });
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<RetrievedDocument>> SearchAsync(float[] queryVector, int topK, double similarityThreshold, string? tenantId = null, CancellationToken ct = default)
    {
        var vectorStr = string.Join(",", queryVector);
        var sql = $@"
            SELECT d.id AS DocumentId, d.title AS Title, d.source AS Source,
                   c.section AS Section, c.content AS Content,
                   1 - (e.vector <=> '{vectorStr}'::vector) AS Similarity
            FROM embeddings e
            JOIN chunks c ON c.id = e.chunk_id
            JOIN documents d ON d.id = c.document_id
            WHERE 1 - (e.vector <=> '{vectorStr}'::vector) >= {similarityThreshold}
            {(tenantId != null ? $"AND d.tenant_id = '{tenantId}'" : "")}
            ORDER BY e.vector <=> '{vectorStr}'::vector
            LIMIT {topK}";

        return await _db.Database.SqlQueryRaw<RetrievedDocument>(sql).ToListAsync(ct);
    }

    public async Task<List<RetrievedDocument>> HybridSearchAsync(float[] queryVector, string queryText, int topK, double similarityThreshold, string? tenantId = null, CancellationToken ct = default)
    {
        var vectorStr = string.Join(",", queryVector);
        var escapedQuery = queryText.Replace("'", "''");
        var sql = $@"
            WITH vector_scores AS (
                SELECT c.id AS chunk_id, 1 - (e.vector <=> '{vectorStr}'::vector) AS vector_score
                FROM embeddings e JOIN chunks c ON c.id = e.chunk_id
                JOIN documents d ON d.id = c.document_id
                WHERE 1 - (e.vector <=> '{vectorStr}'::vector) >= {similarityThreshold}
                {(tenantId != null ? $"AND d.tenant_id = '{tenantId}'" : "")}
            ),
            text_scores AS (
                SELECT c.id AS chunk_id,
                       ts_rank(to_tsvector('english', c.content), plainto_tsquery('english', '{escapedQuery}')) AS text_score
                FROM chunks c
                WHERE to_tsvector('english', c.content) @@ plainto_tsquery('english', '{escapedQuery}')
            ),
            combined AS (
                SELECT COALESCE(v.chunk_id, t.chunk_id) AS chunk_id,
                       COALESCE(v.vector_score, 0) * 0.7 + COALESCE(t.text_score, 0) * 0.3 AS score
                FROM vector_scores v FULL OUTER JOIN text_scores t ON v.chunk_id = t.chunk_id
            )
            SELECT d.id AS DocumentId, d.title AS Title, d.source AS Source,
                   c.section AS Section, c.content AS Content, combined.score AS Similarity
            FROM combined
            JOIN chunks c ON c.id = combined.chunk_id
            JOIN documents d ON d.id = c.document_id
            ORDER BY combined.score DESC
            LIMIT {topK}";

        return await _db.Database.SqlQueryRaw<RetrievedDocument>(sql).ToListAsync(ct);
    }

    public async Task<int> GetChunkCountAsync(Guid documentId, CancellationToken ct = default) =>
        await _db.Chunks.CountAsync(c => c.DocumentId == documentId, ct);
}
