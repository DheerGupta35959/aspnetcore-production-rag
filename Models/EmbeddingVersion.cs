namespace AspNetCoreProductionRAG.Models;

public static class EmbeddingVersion
{
    // Semantic version for the embedding model configuration.
    // Bump when changing models to trigger re-embedding.
    public const string Current = "2.0";

    // History of versions for rollback tracking
    public static readonly string[] History = ["1.0", "2.0"];

    public static bool IsCompatible(string version) =>
        version == Current;
}
