namespace AspNetCoreProductionRAG.Models;

public class UploadResult
{
    public Guid DocumentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ChunkCount { get; set; }
}

public class DocumentListResponse
{
    public List<DocumentSummary> Documents { get; set; } = new();
    public int TotalCount { get; set; }
}

public class DocumentSummary
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public int ChunkCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ErrorResponse
{
    public string Error { get; set; } = string.Empty;
    public string? Detail { get; set; }
}
