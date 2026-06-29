using Microsoft.Extensions.Logging;
using AspNetCoreProductionRAG.Models;
using AspNetCoreProductionRAG.Services;

namespace AspNetCoreProductionRAG.Tests;

public class PromptBuilderTests
{
    [Fact]
    public void Build_IncludesAllSources()
    {
        var log = Mock.Of<ILogger<PromptBuilder>>();
        var builder = new PromptBuilder(log);

        var sources = new List<RetrievedDocument>
        {
            new() { Title = "Doc1", Source = "file1.pdf", Section = "2.1", Content = "Content A", Similarity = 0.95 },
            new() { Title = "Doc2", Source = "file2.md", Section = "3.0", Content = "Content B", Similarity = 0.85 }
        };

        var (system, user) = builder.Build("What is X?", sources);

        Assert.Contains("Source: file1.pdf", user);
        Assert.Contains("Source: file2.md", user);
        Assert.Contains("Content A", user);
        Assert.Contains("Content B", user);
        Assert.Contains("What is X?", user);
    }

    [Fact]
    public void Build_IncludesSourceReferences()
    {
        var log = Mock.Of<ILogger<PromptBuilder>>();
        var builder = new PromptBuilder(log);

        var sources = new List<RetrievedDocument>
        {
            new() { Title = "Handbook", Source = "HR-Handbook.pdf", Section = "3.2", Content = "Policy content", Similarity = 0.99 }
        };

        var (_, user) = builder.Build("What is the policy?", sources);

        Assert.Contains("[Source: HR-Handbook.pdf, Section: 3.2]", user);
        Assert.Contains("Policy content", user);
    }

    [Fact]
    public void Build_IncludesSystemInstructions()
    {
        var log = Mock.Of<ILogger<PromptBuilder>>();
        var builder = new PromptBuilder(log);

        var (system, _) = builder.Build("test", new List<RetrievedDocument>());

        Assert.Contains("Answer ONLY using the provided context", system);
    }
}
