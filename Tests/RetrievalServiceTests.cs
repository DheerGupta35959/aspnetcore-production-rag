using Microsoft.Extensions.Logging;
using AspNetCoreProductionRAG.Infrastructure;
using AspNetCoreProductionRAG.Models;
using AspNetCoreProductionRAG.Services;

namespace AspNetCoreProductionRAG.Tests;

public class RetrievalServiceTests
{
    [Fact]
    public async Task SearchAsync_DeduplicatesByDocumentAndSection()
    {
        var query = "test query";

        var embedding = new Mock<IEmbeddingService>();
        embedding.Setup(e => e.GenerateEmbeddingAsync(It.IsAny<string>(), null, default))
                 .ReturnsAsync(new float[] { 0.1f, 0.2f, 0.3f });

        var repo = new Mock<IDocumentRepository>();
        var docId = Guid.NewGuid();
        repo.Setup(r => r.HybridSearchAsync(It.IsAny<float[]>(), query, 5, 0.0, null, default))
            .ReturnsAsync(new List<RetrievedDocument>
            {
                new() { DocumentId = docId, Section = "A", Content = "dup1", Similarity = 0.9 },
                new() { DocumentId = docId, Section = "A", Content = "dup2", Similarity = 0.8 },
                new() { DocumentId = Guid.NewGuid(), Section = "B", Content = "unique", Similarity = 0.7 }
            });

        var log = Mock.Of<ILogger<RetrievalService>>();
        var service = new RetrievalService(embedding.Object, repo.Object, log);

        var results = await service.SearchAsync(query, topK: 5, similarityThreshold: 0.0);

        Assert.Equal(2, results.Count); // deduplicated to 2: one per section
        Assert.Equal(0.9, results[0].Similarity, 2); // highest similarity first
    }

    [Fact]
    public async Task SearchAsync_RespectsThreshold()
    {
        var query = "test";
        var embedding = new Mock<IEmbeddingService>();
        embedding.Setup(e => e.GenerateEmbeddingAsync(It.IsAny<string>(), null, default))
                 .ReturnsAsync(new float[] { 0.1f, 0.2f, 0.3f });

        var repo = new Mock<IDocumentRepository>();
        repo.Setup(r => r.HybridSearchAsync(It.IsAny<float[]>(), query, 5, 0.9, null, default))
            .ReturnsAsync(new List<RetrievedDocument>());

        var log = Mock.Of<ILogger<RetrievalService>>();
        var service = new RetrievalService(embedding.Object, repo.Object, log);

        var results = await service.SearchAsync(query, topK: 5, similarityThreshold: 0.9);

        Assert.Empty(results);
    }
}
