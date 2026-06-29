using System.Text;
using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Services;

public class PromptBuilder
{
    private readonly ILogger<PromptBuilder> _log;

    public PromptBuilder(ILogger<PromptBuilder> log) => _log = log;

    public (string SystemPrompt, string UserPrompt) Build(string question, List<RetrievedDocument> sources)
    {
        var systemPrompt = BuildSystemPrompt();
        var context = BuildContext(sources);
        var userPrompt = $"""
            {context}

            Question: {question}

            Answer the question using only the sources above. If the sources don't contain enough information, say so.
            """;

        _log.LogInformation("Built prompt with {SourceCount} sources, system={SysLen} chars, user={UserLen} chars",
            sources.Count, systemPrompt.Length, userPrompt.Length);

        return (systemPrompt, userPrompt);
    }

    private static string BuildSystemPrompt()
    {
        return """
            You are an AI assistant that answers questions based on provided source documents.
            
            Rules:
            - Answer ONLY using the provided context below.
            - If the context does not contain enough information, say "I cannot answer this based on the available documents."
            - Cite sources using [Source: filename, Section X] at the end of each claim.
            - Do not make up information or use external knowledge.
            - Be concise and precise.
            - Use bullet points for lists.
            """;
    }

    private static string BuildContext(List<RetrievedDocument> sources)
    {
        var sb = new StringBuilder();
        sb.AppendLine("## Retrieved Source Documents");
        sb.AppendLine();

        for (int i = 0; i < sources.Count; i++)
        {
            var s = sources[i];
            sb.AppendLine($"### Source {i + 1}: {s.Title} [Source: {s.Source}, Section: {s.Section}]");
            sb.AppendLine($"Relevance: {s.Similarity:P1}");
            sb.AppendLine(s.Content);
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
