using OpenAI;
using OpenAI.Embeddings;
using Microsoft.Extensions.Caching.Memory;

namespace AspNetCoreProductionRAG.Services;

public class EmbeddingService : IEmbeddingService, IDisposable
{
    private readonly EmbeddingClient _client;
    private readonly IMemoryCache _cache;
    private readonly ILogger<EmbeddingService> _log;
    private readonly SemaphoreSlim _throttle = new(1, 1);
    private string _currentModel;

    public string CurrentModel => _currentModel;
    public int Dimensions => EmbeddingModels.Dimensions(_currentModel);

    public EmbeddingService(string apiKey, string model, IMemoryCache cache, ILogger<EmbeddingService> log)
    {
        _client = new EmbeddingClient(model, apiKey);
        _currentModel = model;
        _cache = cache;
        _log = log;
    }

    public async Task<float[]> GenerateEmbeddingAsync(string text, string? model = null, CancellationToken ct = default)
    {
        var cacheKey = $"emb:{model ?? _currentModel}:{text.GetHashCode()}";
        if (_cache.TryGetValue<float[]>(cacheKey, out var cached))
            return cached!;

        var result = await CallOpenAIAsync(text, model, ct);
        var cacheOpts = new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromHours(24));
        _cache.Set(cacheKey, result, cacheOpts);
        return result;
    }

    public async Task<List<float[]>> GenerateEmbeddingsAsync(IEnumerable<string> texts, string? model = null, CancellationToken ct = default)
    {
        var textList = texts.ToList();
        var results = new List<float[]>(textList.Count);
        var uncached = new List<(int Index, string Text)>();

        for (int i = 0; i < textList.Count; i++)
        {
            var cacheKey = $"emb:{model ?? _currentModel}:{textList[i].GetHashCode()}";
            if (_cache.TryGetValue<float[]>(cacheKey, out var cached))
                results.Add(cached!);
            else
            {
                results.Add([]); // placeholder
                uncached.Add((i, textList[i]));
            }
        }

        if (uncached.Count == 0) return results;

        var sw = System.Diagnostics.Stopwatch.StartNew();
        await _throttle.WaitAsync(ct);
        try
        {
            var opts = new EmbeddingGenerationOptions { Dimensions = Dimensions };
            var batchResult = await _client.GenerateEmbeddingsAsync(uncached.Select(x => x.Text), opts, ct);
            sw.Stop();

            _log.LogInformation("Embedded {Count} texts in {Ms}ms with model {Model}",
                uncached.Count, sw.ElapsedMilliseconds, model ?? _currentModel);

            for (int i = 0; i < batchResult.Value.Count; i++)
            {
                var vector = batchResult.Value[i].ToFloats().ToArray();
                var idx = uncached[i].Index;
                results[idx] = vector;
                var cacheKey = $"emb:{model ?? _currentModel}:{uncached[i].Text.GetHashCode()}";
                _cache.Set(cacheKey, vector, TimeSpan.FromHours(24));
            }
        }
        finally
        {
            _throttle.Release();
        }

        return results;
    }

    private async Task<float[]> CallOpenAIAsync(string text, string? model, CancellationToken ct)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await _throttle.WaitAsync(ct);
        try
        {
            var opts = new EmbeddingGenerationOptions { Dimensions = Dimensions };
            var result = await _client.GenerateEmbeddingAsync(text, opts, ct);
            sw.Stop();
            _log.LogInformation("Embedded text ({Len} chars) in {Ms}ms with model {Model}",
                text.Length, sw.ElapsedMilliseconds, model ?? _currentModel);
            return result.Value.ToFloats().ToArray();
        }
        finally
        {
            _throttle.Release();
        }
    }

    public void Dispose() => _throttle.Dispose();
}
