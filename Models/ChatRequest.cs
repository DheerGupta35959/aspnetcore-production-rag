namespace AspNetCoreProductionRAG.Models;

public class ChatRequest
{
    public string Question { get; set; } = string.Empty;
    public int TopK { get; set; } = 5;
    public double SimilarityThreshold { get; set; } = 0.5;
    public string? EmbeddingModel { get; set; }
    public string? TenantId { get; set; }
    public bool UseHybridSearch { get; set; } = true;
}
