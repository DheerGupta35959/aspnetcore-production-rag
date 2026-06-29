using System.Collections.Concurrent;
using System.Diagnostics;
using AspNetCoreProductionRAG.Infrastructure;
using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.BackgroundJobs;

public interface IDocumentIngestionQueue
{
    void Enqueue(Document document, string content);
    Task<(Document Document, string Content)?> DequeueAsync(CancellationToken ct);
}

public class DocumentIngestionQueue : IDocumentIngestionQueue
{
    private readonly ConcurrentQueue<(Document Document, string Content)> _queue = new();
    private readonly SemaphoreSlim _signal = new(0);

    public void Enqueue(Document document, string content)
    {
        _queue.Enqueue((document, content));
        _signal.Release();
    }

    public async Task<(Document Document, string Content)?> DequeueAsync(CancellationToken ct)
    {
        await _signal.WaitAsync(ct);
        if (_queue.TryDequeue(out var item))
            return item;
        return null;
    }
}

public class DocumentIngestionBackgroundService : BackgroundService
{
    private readonly IDocumentIngestionQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DocumentIngestionBackgroundService> _log;

    public DocumentIngestionBackgroundService(
        IDocumentIngestionQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<DocumentIngestionBackgroundService> log)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("Document ingestion background service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var item = await _queue.DequeueAsync(stoppingToken);
                if (item == null) continue;

                await ProcessDocumentAsync(item.Value.Document, item.Value.Content, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error processing document ingestion queue item");
            }
        }
    }

    private async Task ProcessDocumentAsync(Document document, string content, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        using var scope = _scopeFactory.CreateScope();
        var chunking = scope.ServiceProvider.GetRequiredService<Services.IChunkingService>();
        var embedding = scope.ServiceProvider.GetRequiredService<Services.IEmbeddingService>();
        var repo = scope.ServiceProvider.GetRequiredService<IDocumentRepository>();

        try
        {
            // 1. Chunk
            var chunks = chunking.ChunkDocument(document, content);
            document.Version = 1;

            // 2. Save document + chunks
            await repo.CreateDocumentAsync(document, ct);
            await repo.SaveChunksAsync(chunks, ct);

            // 3. Generate embeddings in batch
            var texts = chunks.Select(c => c.Content);
            var vectors = await embedding.GenerateEmbeddingsAsync(texts, null, ct);

            var embeddings = chunks.Zip(vectors, (chunk, vector) => (chunk.Id, vector));
            await repo.SaveEmbeddingsAsync(embeddings, ct);

            sw.Stop();
            _log.LogInformation(
                "Ingested document '{Title}' ({Id}): {Chunks} chunks, {Embeddings} embeddings, {Elapsed}ms",
                document.Title, document.Id, chunks.Count, vectors.Count(v => v.Length > 0), sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to ingest document '{Title}' ({Id}) after {Elapsed}ms",
                document.Title, document.Id, sw.ElapsedMilliseconds);
            throw;
        }
    }
}
