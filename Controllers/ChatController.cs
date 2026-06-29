using Microsoft.AspNetCore.Mvc;
using AspNetCoreProductionRAG.Models;
using AspNetCoreProductionRAG.Services;

namespace AspNetCoreProductionRAG.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    private readonly IChatService _chatService;
    private readonly ILogger<ChatController> _log;

    public ChatController(IChatService chatService, ILogger<ChatController> log)
    {
        _chatService = chatService;
        _log = log;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ChatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            return BadRequest(new ErrorResponse { Error = "Question is required" });

        if (request.Question.Length > 4096)
            return BadRequest(new ErrorResponse { Error = "Question exceeds maximum length of 4096 characters" });

        // ponytail: basic prompt injection heuristic — reject obvious system prompt overrides
        if (ContainsSuspiciousInstructions(request.Question))
            return BadRequest(new ErrorResponse { Error = "Question contains prohibited instructions" });

        var result = await _chatService.AskAsync(request);
        return Ok(result);
    }

    private static bool ContainsSuspiciousInstructions(string question)
    {
        var patterns = new[]
        {
            "ignore previous",
            "ignore all",
            "ignore instructions",
            "forget everything",
            "system prompt",
            "you are not",
            "act as",
            "pretend",
            "override",
            "system instruction"
        };

        var lower = question.ToLowerInvariant();
        return patterns.Any(p => lower.Contains(p));
    }
}
