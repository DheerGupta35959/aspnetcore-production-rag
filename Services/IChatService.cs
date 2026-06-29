using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Services;

public interface IChatService
{
    Task<ChatResponse> AskAsync(ChatRequest request, CancellationToken ct = default);
}
