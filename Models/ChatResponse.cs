namespace AspNetCoreProductionRAG.Models;

public class ChatResponse
{
    public string Answer { get; set; } = string.Empty;
    public List<RetrievedDocument> Sources { get; set; } = new();
    public UsageInfo Usage { get; set; } = new();
}

public class RetrievedDocument
{
    public Guid DocumentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public double Similarity { get; set; }
}

public class UsageInfo
{
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens => PromptTokens + CompletionTokens;
    public long EmbeddingLatencyMs { get; set; }
    public long RetrievalLatencyMs { get; set; }
    public long CompletionLatencyMs { get; set; }
}
