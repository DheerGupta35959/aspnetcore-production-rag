namespace AspNetCoreProductionRAG.Models;

public class Embedding
{
    public Guid ChunkId { get; set; }
    public float[] Vector { get; set; } = Array.Empty<float>();
    public Chunk Chunk { get; set; } = null!;
}
