using Microsoft.Extensions.Logging;
using AspNetCoreProductionRAG.Models;
using AspNetCoreProductionRAG.Services;

namespace AspNetCoreProductionRAG.Tests;

public class ChunkingServiceTests
{
    private readonly ChunkingService _service;

    public ChunkingServiceTests()
    {
        var log = Mock.Of<ILogger<ChunkingService>>();
        _service = new ChunkingService(log);
    }

    [Fact]
    public void ChunkMarkdown_SplitsAtHeadings()
    {
        var content = """
            # Introduction
            This is the intro paragraph.
            
            ## Installation
            Run the installer.
            
            ## Usage
            Call the API.
            """;
        var doc = new Document { Id = Guid.NewGuid(), Source = "test.md" };

        var chunks = _service.ChunkDocument(doc, content);

        Assert.NotEmpty(chunks);
        Assert.Contains(chunks, c => c.Section.Contains("Introduction") || c.Section == "Introduction");
    }

    [Fact]
    public void ChunkByParagraphs_SplitsLargeContent()
    {
        var content = string.Join("\n\n", Enumerable.Range(0, 20).Select(i => $"Paragraph {i}: " + new string('x', 200)));
        var doc = new Document { Id = Guid.NewGuid(), Source = "test.txt" };

        var chunks = _service.ChunkDocument(doc, content);

        Assert.True(chunks.Count > 1, "Should produce multiple chunks");
        foreach (var chunk in chunks)
        {
            Assert.InRange(chunk.TokenCount, 1, 600);
        }
    }

    [Fact]
    public void ChunkCode_SplitsAtClassBoundaries()
    {
        var content = """
            public class ServiceA
            {
                public void DoA() { }
            }
            
            public class ServiceB
            {
                public void DoB() { }
            }
            """;
        var doc = new Document { Id = Guid.NewGuid(), Source = "test.cs" };

        var chunks = _service.ChunkDocument(doc, content);

        Assert.True(chunks.Count >= 2);
    }

    [Fact]
    public void EstimateTokens_ReturnsExpected()
    {
        Assert.Equal(0, ChunkingService.EstimateTokens(""));
        Assert.Equal(4, ChunkingService.EstimateTokens("Hello, World!"));
        Assert.Equal(250, ChunkingService.EstimateTokens(new string('x', 1000)));
    }

    [Fact]
    public void EmptyContent_ReturnsNoChunks()
    {
        var doc = new Document { Id = Guid.NewGuid(), Source = "empty.txt" };
        var chunks = _service.ChunkDocument(doc, "");
        Assert.Empty(chunks);
    }
}
