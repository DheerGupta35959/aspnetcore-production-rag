# AspNetCoreProductionRAG

A production-ready Retrieval-Augmented Generation (RAG) system built with **ASP.NET Core 10**, **PostgreSQL + pgvector**, and **OpenAI GPT-4o**.

Built for engineers who need semantic search over enterprise documents without vendor lock-in, excessive operational overhead, or fragile one-shot demos.

---

## What This Solves

RAG lets you query your own documents using natural language. Instead of fine-tuning a model (expensive, brittle, outdated the moment data changes), RAG retrieves the most relevant content at query time and feeds it to the LLM as context.

This project implements the full pipeline:

```
Upload → Chunk → Embed → Index → Search → Prompt → LLM → Answer
```

Every stage is built for observability, failure recovery, and horizontal scaling.

---

## Architecture

```
┌──────────────┐     ┌──────────────┐     ┌──────────────┐
│  Client       │────▶│  ASP.NET API  │────▶│  PostgreSQL   │
│  (HTTP)       │◀────│  (Controllers)│◀────│  + pgvector   │
└──────────────┘     └──────┬───────┘     └──────────────┘
                            │
                     ┌──────▼───────┐
                     │  OpenAI       │
                     │  GPT-4o +     │
                     │  Embeddings   │
                     └──────────────┘
```

### Core Flow

1. **Upload** — Documents are accepted via HTTP and queued for async processing
2. **Chunk** — Content is split into semantic chunks (Markdown-aware, code-aware, or paragraph-based)
3. **Embed** — Each chunk is vectorized via `text-embedding-3-small` or `text-embedding-3-large`
4. **Index** — Vectors are stored in PostgreSQL with IVFFlat indexing
5. **Search** — User questions are embedded, then matched via cosine similarity + BM25 hybrid search
6. **Prompt** — Top-K results are structured with source citations into a GPT-4o prompt
7. **Answer** — The LLM responds with inline citations

---

## Why PostgreSQL + pgvector

| Factor | PostgreSQL + pgvector | Pinecone | Azure AI Search | Weaviate | Chroma |
|---|---|---|---|---|---|
| Infrastructure cost | $0 (existing DB) | $$$ per GB | $ per query | $$ per node | $0 (embedded) |
| Operational overhead | None (already managed) | New service | New service | New service | Minimal |
| Vector + metadata search | Single query | Two systems | Two systems | Single query | Limited |
| Full-text search | Built-in (BM25) | External | Built-in | Built-in | No |
| Multi-tenant RLS | Native PostgreSQL | Application-level | Application-level | Application-level | Application-level |
| Vendor lock-in | None | High | High | Moderate | Low |
| ACID compliance | Yes | No | No | No | No |
| HA/DR | Standard PostgreSQL | Managed | Managed | Managed | None |

For internal enterprise systems where PostgreSQL already exists, adding pgvector is a single `CREATE EXTENSION` command. No new infrastructure, no new credentials, no new blast radius.

---

## Getting Started

### Prerequisites

- .NET 10 SDK
- PostgreSQL 16+ with pgvector
- OpenAI API key

### Configuration

Set your OpenAI key:

```bash
# Windows
setx OPENAI_API_KEY "sk-..."

# Linux/macOS
export OPENAI_API_KEY="sk-..."
```

Or add to `appsettings.json`:

```json
{
  "OpenAI": {
    "ApiKey": "sk-...",
    "ChatModel": "gpt-4o",
    "EmbeddingModel": "text-embedding-3-small"
  }
}
```

### Database Setup

```bash
# Apply the schema
psql -U postgres -d ragdb -f Sql/001_schema.sql

# Or run EF migrations (after adding initial migration)
dotnet ef migrations add InitialCreate
dotnet ef database update
```

### Run

```bash
dotnet run
```

API is available at `http://localhost:5000/swagger`.

### Docker

```bash
export OPENAI_API_KEY="sk-..."
docker compose up -d
```

---

## API Reference

### Upload a Document

```http
POST /api/documents/upload
Content-Type: multipart/form-data

file=@policy.pdf
```

Returns `202 Accepted` with a document ID. Processing happens asynchronously.

### Ask a Question

```http
POST /api/chat
Content-Type: application/json

{
  "question": "What is the leave policy?",
  "top_k": 5,
  "similarity_threshold": 0.5,
  "use_hybrid_search": true
}
```

### List Documents

```http
GET /api/documents?skip=0&take=20
```

---

## Chunking Strategy

| Type | Approach | Best For |
|---|---|---|
| **Markdown-aware** | Splits at headings (`#`, `##`, ...) | Wikis, docs, READMEs |
| **Code-aware** | Splits at class/method boundaries | Source code repositories |
| **Paragraph-based** | Splits at `\n\n` with token-size cap | PDFs, plain text, fallback |

Default chunk size: **512 tokens** with **32-token overlap**. This keeps context windows efficient while preserving paragraph boundaries.

---

## Embedding Models

| Model | Dimensions | Cost (per 1M tokens) | Latency | Use Case |
|---|---|---|---|---|
| `text-embedding-3-small` | 1536 | $0.02 | Fast | General purpose, high volume |
| `text-embedding-3-large` | 3072 | $0.13 | Slower | High-accuracy, low-volume queries |

`small` is the default. Switch to `large` when precision requirements justify the 6x cost increase.

---

## Embedding Versioning

Defined in `Models/EmbeddingVersion.cs`. Bump the version constant when changing models. Chunks with stale versions can be re-embedded without reprocessing the original documents.

---

## Observability

Structured Serilog logs capture:

- Embedding latency and model used
- Retrieval latency and result count
- Prompt and completion token counts
- Similarity scores and source documents
- HTTP request duration and status codes

Example log line:

```
Chat completed: question='What is the leave policy?', sources=5,
tokens=1247/312, retrieval=340ms, completion=1200ms, total=1560ms
```

These metrics directly diagnose:

- **High retrieval latency** → slow embedding or missing indexes
- **Low similarity scores** → poor chunking or wrong embedding model
- **High prompt tokens** → too many or too large chunks sent to LLM
- **Empty results** → threshold too strict or no relevant documents

---

## Security

| Layer | Implementation |
|---|---|
| **Prompt injection** | Blacklist pattern matching on question input |
| **File validation** | Size limit (10 MB), extension whitelist (.pdf, .md, .txt) |
| **Row-level security** | PostgreSQL RLS policies on documents/chunks/embeddings |
| **Embedding protection** | Embeddings are never exposed through API responses |

---

## Common Mistakes

| ❌ Mistake | ✅ Fix |
|---|---|
| One embedding for an entire PDF | Chunk at paragraph/section boundaries |
| 5000+ token chunks | Max 512 tokens per chunk |
| No metadata stored | Track document, section, version for attribution |
| No similarity threshold | Always filter results below 0.3–0.5 |
| Sending every chunk to GPT | Top-K retrieval (5–10 chunks max) |
| No re-indexing strategy | Embedding versioning for model upgrades |
| No source attribution | Citation format in prompt builder |

---

## Testing

```bash
dotnet test Tests/AspNetCoreProductionRAG.Tests.csproj
```

Covers:

- Chunking logic (Markdown, code, paragraph boundaries)
- Retrieval deduplication and threshold filtering
- Prompt builder source attribution
- Token estimation

---

## License

MIT

---

Built by [Dheer Gupta](https://dheergupta.in)
