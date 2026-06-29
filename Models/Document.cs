namespace AspNetCoreProductionRAG.Models;

public class Document
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public Dictionary<string, string> Tags { get; set; } = new();
    public int Version { get; set; } = 1;
    public string? TenantId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<Chunk> Chunks { get; set; } = new List<Chunk>();
}
