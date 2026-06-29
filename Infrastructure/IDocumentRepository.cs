using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Infrastructure;

public interface IDocumentRepository
{
    Task<Document> CreateDocumentAsync(Document document, CancellationToken ct = default);
    Task<Document?> GetDocumentAsync(Guid id, CancellationToken ct = default);
    Task<List<DocumentSummary>> ListDocumentsAsync(string? tenantId = null, int skip = 0, int take = 20, CancellationToken ct = default);
    Task<int> CountDocumentsAsync(string? tenantId = null, CancellationToken ct = default);
    Task DeleteDocumentAsync(Guid id, CancellationToken ct = default);
    Task SaveChunkAsync(Chunk chunk, CancellationToken ct = default);
    Task SaveChunksAsync(IEnumerable<Chunk> chunks, CancellationToken ct = default);
    Task SaveEmbeddingAsync(Guid chunkId, float[] vector, CancellationToken ct = default);
    Task SaveEmbeddingsAsync(IEnumerable<(Guid ChunkId, float[] Vector)> embeddings, CancellationToken ct = default);
    Task<List<RetrievedDocument>> SearchAsync(float[] queryVector, int topK, double similarityThreshold, string? tenantId = null, CancellationToken ct = default);
    Task<List<RetrievedDocument>> HybridSearchAsync(float[] queryVector, string queryText, int topK, double similarityThreshold, string? tenantId = null, CancellationToken ct = default);
    Task<int> GetChunkCountAsync(Guid documentId, CancellationToken ct = default);
}
