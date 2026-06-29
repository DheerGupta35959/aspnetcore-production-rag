using AspNetCoreProductionRAG.Infrastructure;
using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Services;

public class RetrievalService : IRetrievalService
{
    private readonly IEmbeddingService _embedding;
    private readonly IDocumentRepository _repo;
    private readonly ILogger<RetrievalService> _log;

    public RetrievalService(IEmbeddingService embedding, IDocumentRepository repo, ILogger<RetrievalService> log)
    {
        _embedding = embedding;
        _repo = repo;
        _log = log;
    }

    public async Task<List<RetrievedDocument>> SearchAsync(string query, int topK = 5, double similarityThreshold = 0.5,
        string? embeddingModel = null, string? tenantId = null, bool useHybrid = true, CancellationToken ct = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var queryVector = await _embedding.GenerateEmbeddingAsync(query, embeddingModel, ct);
        var embedMs = sw.ElapsedMilliseconds;

        List<RetrievedDocument> results;

        if (useHybrid)
        {
            results = await _repo.HybridSearchAsync(queryVector, query, topK, similarityThreshold, tenantId, ct);
        }
        else
        {
            results = await _repo.SearchAsync(queryVector, topK, similarityThreshold, tenantId, ct);
        }

        sw.Stop();

        // Deduplicate: keep highest similarity per document/section
        results = results
            .GroupBy(r => (r.DocumentId, r.Section))
            .Select(g => g.OrderByDescending(r => r.Similarity).First())
            .OrderByDescending(r => r.Similarity)
            .Take(topK)
            .ToList();

        _log.LogInformation(
            "Search for '{Query}' returned {Count} results (embed={EmbedMs}ms, total={TotalMs}ms, hybrid={Hybrid}, threshold={Threshold})",
            query, results.Count, embedMs, sw.ElapsedMilliseconds, useHybrid, similarityThreshold);

        return results;
    }
}
