using Microsoft.EntityFrameworkCore;
using Serilog;
using AspNetCoreProductionRAG.BackgroundJobs;
using AspNetCoreProductionRAG.Infrastructure;
using AspNetCoreProductionRAG.Middleware;
using AspNetCoreProductionRAG.Services;
using Npgsql;
using Pgvector;
using Microsoft.Extensions.Caching.Memory;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();
builder.Host.UseSerilog();

// ── Database ─────────────────────────────────────────────────────────
var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? "Host=localhost;Database=ragdb;Username=postgres;Password=postgres";

var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
dataSourceBuilder.UseVector();
var dataSource = dataSourceBuilder.Build();

builder.Services.AddDbContext<RagDbContext>(options =>
    options.UseNpgsql(dataSource)
           .UseSnakeCaseNamingConvention());

builder.Services.AddScoped<IDocumentRepository, DocumentRepository>();

// ── OpenAI ───────────────────────────────────────────────────────────
var openAiKey = builder.Configuration["OpenAI:ApiKey"]
    ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("OpenAI API key required (set OpenAI:ApiKey or OPENAI_API_KEY)");

var embeddingModel = builder.Configuration["OpenAI:EmbeddingModel"] ?? "text-embedding-3-small";
var chatModel = builder.Configuration["OpenAI:ChatModel"] ?? "gpt-4o";

// ── Caching ──────────────────────────────────────────────────────────
builder.Services.AddMemoryCache();

// ── Services ─────────────────────────────────────────────────────────
builder.Services.AddSingleton<IEmbeddingService>(sp =>
{
    var cache = sp.GetRequiredService<IMemoryCache>();
    var log = sp.GetRequiredService<ILogger<EmbeddingService>>();
    return new EmbeddingService(openAiKey, embeddingModel, cache, log);
});

builder.Services.AddSingleton<IDocumentIngestionQueue, DocumentIngestionQueue>();
builder.Services.AddScoped<IChunkingService, ChunkingService>();
builder.Services.AddScoped<IRetrievalService, RetrievalService>();
builder.Services.AddScoped<PromptBuilder>();
builder.Services.AddScoped<IChatService>(sp =>
{
    var retrieval = sp.GetRequiredService<IRetrievalService>();
    var promptBuilder = sp.GetRequiredService<PromptBuilder>();
    var log = sp.GetRequiredService<ILogger<ChatService>>();
    return new ChatService(retrieval, promptBuilder, openAiKey, chatModel, log);
});

// ── Background Jobs ─────────────────────────────────────────────────
builder.Services.AddHostedService<DocumentIngestionBackgroundService>();

// ── Controllers + Swagger ───────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
        o.JsonSerializerOptions.WriteIndented = false;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ── CORS ─────────────────────────────────────────────────────────────
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));
}

// ── Build ────────────────────────────────────────────────────────────
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<RagDbContext>();
    try { await db.Database.MigrateAsync(); }
    catch (Exception ex) { Log.Warning(ex, "Database migration failed (non-fatal)"); }
}

// ── Pipeline ─────────────────────────────────────────────────────────
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment()) app.UseCors();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "AspNetCoreProductionRAG v1");
    c.DocumentTitle = "RAG API";
});

app.MapControllers();

app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapGet("/health", () => Results.Ok(new { Status = "healthy", Timestamp = DateTime.UtcNow }));

await app.RunAsync();
