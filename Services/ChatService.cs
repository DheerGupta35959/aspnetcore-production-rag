using OpenAI;
using OpenAI.Chat;
using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Services;

public class ChatService : IChatService
{
    private readonly IRetrievalService _retrieval;
    private readonly PromptBuilder _promptBuilder;
    private readonly ChatClient _chatClient;
    private readonly ILogger<ChatService> _log;

    public ChatService(
        IRetrievalService retrieval,
        PromptBuilder promptBuilder,
        string openAiApiKey,
        string chatModel,
        ILogger<ChatService> log)
    {
        _retrieval = retrieval;
        _promptBuilder = promptBuilder;
        _chatClient = new ChatClient(chatModel, openAiApiKey);
        _log = log;
    }

    public async Task<ChatResponse> AskAsync(ChatRequest request, CancellationToken ct = default)
    {
        var overallSw = System.Diagnostics.Stopwatch.StartNew();
        var response = new ChatResponse();

        var retrievalSw = System.Diagnostics.Stopwatch.StartNew();
        var sources = await _retrieval.SearchAsync(
            request.Question,
            request.TopK,
            request.SimilarityThreshold,
            request.EmbeddingModel,
            request.TenantId,
            request.UseHybridSearch,
            ct);
        retrievalSw.Stop();
        response.Usage.RetrievalLatencyMs = retrievalSw.ElapsedMilliseconds;

        response.Sources = sources;

        var (systemPrompt, userPrompt) = _promptBuilder.Build(request.Question, sources);

        var completionSw = System.Diagnostics.Stopwatch.StartNew();
        var chatResult = await _chatClient.CompleteChatAsync(
            [new SystemChatMessage(systemPrompt), new UserChatMessage(userPrompt)],
            cancellationToken: ct);
        completionSw.Stop();
        response.Usage.CompletionLatencyMs = completionSw.ElapsedMilliseconds;

        response.Answer = chatResult.Value.Content[0].Text;

        if (chatResult.Value.Usage != null)
        {
            response.Usage.PromptTokens = chatResult.Value.Usage.InputTokenCount;
            response.Usage.CompletionTokens = chatResult.Value.Usage.OutputTokenCount;
        }

        overallSw.Stop();

        _log.LogInformation(
            "Chat completed: question='{Q}', sources={SrcCount}, tokens={Prompt}/{Comp}, " +
            "retrieval={RetMs}ms, completion={CompMs}ms, total={TotalMs}ms",
            request.Question, sources.Count,
            response.Usage.PromptTokens, response.Usage.CompletionTokens,
            response.Usage.RetrievalLatencyMs, response.Usage.CompletionLatencyMs,
            overallSw.ElapsedMilliseconds);

        return response;
    }
}
