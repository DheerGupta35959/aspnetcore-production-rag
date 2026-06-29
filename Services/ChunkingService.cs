using System.Text.RegularExpressions;
using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Services;

public class ChunkingService : IChunkingService
{
    private readonly ILogger<ChunkingService> _log;
    private const int MaxTokens = 512;
    private const int OverlapTokens = 32;

    // Rough: 1 token ≈ 4 chars for English
    private const int CharsPerToken = 4;

    public ChunkingService(ILogger<ChunkingService> log) => _log = log;

    public List<Chunk> ChunkDocument(Document document, string content)
    {
        var extension = Path.GetExtension(document.Source).ToLowerInvariant();
        var chunks = extension switch
        {
            ".md" => ChunkMarkdown(content, document),
            ".pdf" => ChunkByParagraphs(content, document),
            ".txt" => ChunkByParagraphs(content, document),
            ".cs" or ".ts" or ".js" or ".py" or ".java" or ".fs" => ChunkCode(content, document),
            _ => ChunkByParagraphs(content, document)
        };

        _log.LogInformation("Chunked '{Source}' into {Count} chunks ({FileType})",
            document.Source, chunks.Count, extension);

        return chunks;
    }

    // Markdown-aware chunking: split at headings
    private List<Chunk> ChunkMarkdown(string content, Document document)
    {
        var chunks = new List<Chunk>();
        var sections = Regex.Split(content, @"(?=^#{1,6}\s)").Where(s => !string.IsNullOrWhiteSpace(s)).ToList();

        if (sections.Count == 0)
        {
            sections.Add(content);
        }

        foreach (var section in sections)
        {
            var heading = "";
            var headingMatch = Regex.Match(section, @"^(#{1,6})\s+(.+)$", RegexOptions.Multiline);
            if (headingMatch.Success)
                heading = headingMatch.Groups[2].Value.Trim();

            var paragraphChunks = SplitIntoParagraphs(section, document, heading);
            chunks.AddRange(paragraphChunks);
        }

        return chunks;
    }

    // Code-aware chunking: split at class/method boundaries
    private List<Chunk> ChunkCode(string content, Document document)
    {
        var chunks = new List<Chunk>();
        var sections = Regex.Split(content, @"(?=^\s*(public|private|protected|internal|static|class|def|function|async)\s)")
                           .Where(s => !string.IsNullOrWhiteSpace(s)).ToList();

        if (sections.Count == 0) sections.Add(content);

        int chunkIndex = 0;
        foreach (var section in sections)
        {
            var sectionName = "";
            var nameMatch = Regex.Match(section, @"(class|def|function)\s+(\w+)");
            if (nameMatch.Success)
                sectionName = nameMatch.Groups[2].Value;

            var chunk = new Chunk
            {
                Id = Guid.NewGuid(),
                DocumentId = document.Id,
                Section = $"{document.Source}/{sectionName}",
                Content = section.Trim(),
                ChunkIndex = chunkIndex++,
                EmbeddingVersion = EmbeddingVersion.Current
            };
            chunk.TokenCount = EstimateTokens(chunk.Content);
            chunks.Add(chunk);
        }

        return chunks;
    }

    // Paragraph-based chunking (fallback for PDF/TXT)
    private List<Chunk> ChunkByParagraphs(string content, Document document)
    {
        return SplitIntoParagraphs(content, document, "");
    }

    private List<Chunk> SplitIntoParagraphs(string content, Document document, string section)
    {
        var chunks = new List<Chunk>();
        var paragraphs = Regex.Split(content, @"\n\s*\n")
                              .Select(p => p.Trim())
                              .Where(p => p.Length > 0)
                              .ToList();

        int chunkIndex = 0;
        var currentBuilder = new System.Text.StringBuilder();
        int currentTokens = 0;

        foreach (var para in paragraphs)
        {
            var paraTokens = EstimateTokens(para);

            if (currentTokens + paraTokens > MaxTokens && currentBuilder.Length > 0)
            {
                chunks.Add(CreateChunk(document, section, currentBuilder.ToString(), chunkIndex++));
                currentBuilder.Clear();
                currentTokens = 0;
            }

            currentBuilder.AppendLine(para);

            // Handle oversized paragraphs
            if (EstimateTokens(currentBuilder.ToString()) > MaxTokens)
            {
                var text = currentBuilder.ToString();
                while (text.Length > 0)
                {
                    var take = Math.Min(text.Length, MaxTokens * CharsPerToken);
                    var chunkText = text[..take];
                    chunks.Add(CreateChunk(document, section, chunkText.Trim(), chunkIndex++));
                    text = text[take..];
                }
                currentBuilder.Clear();
                currentTokens = 0;
            }
            else
            {
                currentTokens = EstimateTokens(currentBuilder.ToString());
            }
        }

        if (currentBuilder.Length > 0)
            chunks.Add(CreateChunk(document, section, currentBuilder.ToString(), chunkIndex++));

        return chunks;
    }

    private static Chunk CreateChunk(Document document, string section, string content, int chunkIndex)
    {
        var chunk = new Chunk
        {
            Id = Guid.NewGuid(),
            DocumentId = document.Id,
            Section = section,
            Content = content.Trim(),
            ChunkIndex = chunkIndex,
            EmbeddingVersion = EmbeddingVersion.Current
        };
        chunk.TokenCount = EstimateTokens(chunk.Content);
        return chunk;
    }

    // ponytail: simple char-count heuristic, switch to tiktoken if accuracy matters
    public static int EstimateTokens(string text) =>
        string.IsNullOrEmpty(text) ? 0 : (int)Math.Ceiling(text.Length / 4.0);
}
