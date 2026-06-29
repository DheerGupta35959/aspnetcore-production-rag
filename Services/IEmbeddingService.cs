namespace AspNetCoreProductionRAG.Services;

public interface IEmbeddingService
{
    Task<float[]> GenerateEmbeddingAsync(string text, string? model = null, CancellationToken ct = default);
    Task<List<float[]>> GenerateEmbeddingsAsync(IEnumerable<string> texts, string? model = null, CancellationToken ct = default);
    string CurrentModel { get; }
    int Dimensions { get; }
}

public enum EmbeddingModel
{
    Small,  // text-embedding-3-small
    Large   // text-embedding-3-large
}

public static class EmbeddingModels
{
    public const string Small = "text-embedding-3-small";
    public const string Large = "text-embedding-3-large";

    public static int Dimensions(string model) => model switch
    {
        Small => 1536,
        Large => 3072,
        _ => 1536
    };
}
