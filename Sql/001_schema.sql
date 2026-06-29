-- Enable pgvector extension
CREATE EXTENSION IF NOT EXISTS vector;

-- Documents table
CREATE TABLE IF NOT EXISTS documents (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    title VARCHAR(500) NOT NULL,
    source VARCHAR(1000),
    content_type VARCHAR(100),
    file_size BIGINT DEFAULT 0,
    tags JSONB DEFAULT '{}',
    version INTEGER DEFAULT 1,
    tenant_id VARCHAR(100),
    created_at TIMESTAMPTZ DEFAULT NOW(),
    updated_at TIMESTAMPTZ DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_documents_tenant_id ON documents(tenant_id);
CREATE INDEX IF NOT EXISTS idx_documents_created_at ON documents(created_at DESC);

-- Chunks table
CREATE TABLE IF NOT EXISTS chunks (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id UUID NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
    section VARCHAR(500) DEFAULT '',
    content TEXT NOT NULL,
    token_count INTEGER DEFAULT 0,
    chunk_index INTEGER DEFAULT 0,
    embedding_version VARCHAR(50) DEFAULT '',
    created_at TIMESTAMPTZ DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_chunks_document_id ON chunks(document_id);
CREATE INDEX IF NOT EXISTS idx_chunks_embedding_version ON chunks(embedding_version);

-- Embeddings table (one-to-one with chunks)
CREATE TABLE IF NOT EXISTS embeddings (
    chunk_id UUID PRIMARY KEY REFERENCES chunks(id) ON DELETE CASCADE,
    vector VECTOR(1536) NOT NULL
);

-- IVFFlat index for approximate nearest neighbor search
CREATE INDEX IF NOT EXISTS idx_embeddings_vector
    ON embeddings
    USING ivfflat (vector vector_cosine_ops)
    WITH (lists = 100);

-- Full-text search index on chunks
CREATE INDEX IF NOT EXISTS idx_chunks_content_fts
    ON chunks
    USING GIN (to_tsvector('english', content));

-- Row Level Security
ALTER TABLE documents ENABLE ROW LEVEL SECURITY;
ALTER TABLE chunks ENABLE ROW LEVEL SECURITY;
ALTER TABLE embeddings ENABLE ROW LEVEL SECURITY;

-- Multi-tenant policies
CREATE POLICY tenant_isolation_documents ON documents
    USING (tenant_id = current_setting('app.tenant_id') OR tenant_id IS NULL);

CREATE POLICY tenant_isolation_chunks ON chunks
    USING (document_id IN (SELECT id FROM documents WHERE tenant_id = current_setting('app.tenant_id') OR tenant_id IS NULL));

CREATE POLICY tenant_isolation_embeddings ON embeddings
    USING (chunk_id IN (SELECT c.id FROM chunks c JOIN documents d ON d.id = c.document_id WHERE d.tenant_id = current_setting('app.tenant_id') OR d.tenant_id IS NULL));
