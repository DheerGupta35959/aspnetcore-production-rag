using System.Net;
using System.Text.Json;
using AspNetCoreProductionRAG.Models;

namespace AspNetCoreProductionRAG.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _log;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> log)
    {
        _next = next;
        _log = log;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException)
        {
            // Client disconnected, not an error
        }
        catch (ArgumentException ex)
        {
            await WriteErrorAsync(context, HttpStatusCode.BadRequest, ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            await WriteErrorAsync(context, HttpStatusCode.NotFound, ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            await WriteErrorAsync(context, HttpStatusCode.Forbidden, ex.Message);
        }
        catch (HttpRequestException ex) when (ex.Message.Contains("OpenAI"))
        {
            _log.LogError(ex, "OpenAI API error");
            await WriteErrorAsync(context, HttpStatusCode.ServiceUnavailable, "AI service temporarily unavailable");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Unhandled exception: {Message}", ex.Message);
            await WriteErrorAsync(context, HttpStatusCode.InternalServerError, "An internal error occurred");
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, HttpStatusCode statusCode, string message)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;
        var response = new ErrorResponse { Error = message };
        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}
