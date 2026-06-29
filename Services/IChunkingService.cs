using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Services;

public interface IChunkingService
{
    List<Chunk> ChunkDocument(Document document, string content);
}

public class ChunkResult
{
    public List<Chunk> Chunks { get; set; } = new();
    public int TotalTokens { get; set; }
}
