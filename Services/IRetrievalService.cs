using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Services;

public interface IRetrievalService
{
    Task<List<RetrievedDocument>> SearchAsync(string query, int topK = 5, double similarityThreshold = 0.5,
        string? embeddingModel = null, string? tenantId = null, bool useHybrid = true, CancellationToken ct = default);
}
