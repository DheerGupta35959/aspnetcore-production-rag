using Microsoft.AspNetCore.Mvc;
using AspNetCoreProductionRAG.BackgroundJobs;
using AspNetCoreProductionRAG.Infrastructure;
using AspNetCoreProductionRAG.Models;
using AspNetCoreProductionRAG.Validators;

namespace AspNetCoreProductionRAG.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DocumentsController : ControllerBase
{
    private readonly IDocumentRepository _repo;
    private readonly IDocumentIngestionQueue _queue;
    private readonly ILogger<DocumentsController> _log;

    public DocumentsController(IDocumentRepository repo, IDocumentIngestionQueue queue, ILogger<DocumentsController> log)
    {
        _repo = repo;
        _queue = queue;
        _log = log;
    }

    [HttpPost("upload")]
    [ProducesResponseType(typeof(UploadResult), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile file, [FromQuery] string? tenantId = null)
    {
        DocumentValidator.Validate(file);

        string content;
        using (var reader = new StreamReader(file.OpenReadStream()))
            content = await reader.ReadToEndAsync();

        var document = new Document
        {
            Id = Guid.NewGuid(),
            Title = Path.GetFileNameWithoutExtension(file.FileName),
            Source = file.FileName,
            ContentType = file.ContentType,
            FileSize = file.Length,
            TenantId = tenantId
        };

        _queue.Enqueue(document, content);

        _log.LogInformation("Accepted upload: {File} ({Size} bytes), docId={Id}, tenant={Tenant}",
            file.FileName, file.Length, document.Id, tenantId);

        return Accepted(new UploadResult
        {
            DocumentId = document.Id,
            Title = document.Title,
            Status = "processing",
            ChunkCount = 0
        });
    }

    [HttpGet]
    [ProducesResponseType(typeof(DocumentListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? tenantId = null, [FromQuery] int skip = 0, [FromQuery] int take = 20)
    {
        var documents = await _repo.ListDocumentsAsync(tenantId, skip, take);
        var total = await _repo.CountDocumentsAsync(tenantId);
        return Ok(new DocumentListResponse { Documents = documents, TotalCount = total });
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DocumentSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id)
    {
        var doc = await _repo.GetDocumentAsync(id);
        if (doc == null) return NotFound(new ErrorResponse { Error = "Document not found" });

        var summary = new DocumentSummary
        {
            Id = doc.Id,
            Title = doc.Title,
            Source = doc.Source,
            ContentType = doc.ContentType,
            ChunkCount = doc.Chunks.Count,
            CreatedAt = doc.CreatedAt
        };
        return Ok(summary);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _repo.DeleteDocumentAsync(id);
        return NoContent();
    }
}
