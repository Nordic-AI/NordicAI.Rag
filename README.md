# NordicAI.Rag

A composable, provider-agnostic RAG (Retrieval-Augmented Generation) pipeline library for .NET 8.

[![Build](https://github.com/Nordic-AI/NordicAI.Rag/actions/workflows/ci.yml/badge.svg)](https://github.com/Nordic-AI/NordicAI.Rag/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

## Why

Most RAG implementations are tightly coupled to a single vector store or embedding provider. This library provides clean abstractions so you can swap chunkers, embedders, vector stores, and rerankers independently, without touching pipeline logic.

## Architecture

```
NordicAI.Rag.sln
├── src/
│   ├── NordicAI.Rag.Core/          # Abstractions, models, pipeline engine
│   ├── NordicAI.Rag.Chunking/      # Built-in chunking strategies
│   ├── NordicAI.Rag.Embedding/     # Azure OpenAI, OpenAI, Ollama providers
│   ├── NordicAI.Rag.VectorStore/   # InMemory, Qdrant, Azure AI Search
│   ├── NordicAI.Rag.Retrieval/     # Cross-encoder and Cohere rerankers
│   └── NordicAI.Rag.AspNetCore/    # DI extensions, health checks
└── tests/
    └── NordicAI.Rag.Tests/         # Unit + integration tests
```

Each package beyond `Core` is optional. Bring your own embedder? You only need `Core`.

## Quick Start

### Register services

```csharp
builder.Services.AddRagPipeline(rag =>
{
    rag.UseChunker<SlidingWindowChunker>();
    rag.UseEmbedder<AzureOpenAIEmbeddingProvider, AzureOpenAIEmbeddingOptions>(opts =>
    {
        opts.Endpoint = builder.Configuration["AzureOpenAI:Endpoint"]!;
        opts.DeploymentName = "text-embedding-3-small";
        opts.ApiKey = builder.Configuration["AzureOpenAI:ApiKey"]!;
    });
    rag.UseVectorStore<QdrantVectorStore, QdrantOptions>(opts =>
    {
        opts.Host = "localhost";
        opts.CollectionName = "documents";
    });
    rag.UseReranker<CohereReranker, CohereRerankerOptions>(opts =>
    {
        opts.ApiKey = builder.Configuration["Cohere:ApiKey"]!;
    });
});
```

### Ingest a document

```csharp
app.MapPost("/ingest", async (IngestionPipeline pipeline, RawDocument doc) =>
{
    var result = await pipeline.IngestAsync(doc);
    return Results.Ok(result);
});
```

### Retrieve relevant chunks

```csharp
app.MapPost("/retrieve", async (RetrievalPipeline pipeline, string query) =>
{
    var result = await pipeline.RetrieveAsync(query, new RetrievalOptions
    {
        TopK = 20,
        TopN = 5,
        MinScore = 0.7f
    });
    return Results.Ok(result);
});
```

## Pipeline Flow

### Ingestion
```
RawDocument -> IDocumentChunker -> IEmbeddingProvider -> IVectorStore.UpsertBatch
```

### Retrieval
```
Query -> IEmbeddingProvider.Embed -> IVectorStore.Search -> IReranker.Rerank (optional) -> RetrievalResult
```

## Chunking Strategies

| Strategy | Class | Best for |
|---|---|---|
| Fixed-size sliding window | `SlidingWindowChunker` | General text, safe default |
| Sentence-boundary | `SentenceChunker` | Prose, legal text |
| Markdown-aware | `MarkdownChunker` | Technical docs, wikis |
| Recursive character | `RecursiveChunker` | Mixed content, fallback |

All chunkers accept `ChunkerOptions` to configure `MaxTokens`, `OverlapTokens`, and custom `Separators`.

## Providers

### Embedding
- **AzureOpenAIEmbeddingProvider** - text-embedding-3-small/large via Azure OpenAI
- **OpenAIEmbeddingProvider** - Direct OpenAI API
- **OllamaEmbeddingProvider** - Local/on-prem models (e.g. nomic-embed-text)

### Vector Store
- **InMemoryVectorStore** - SIMD-accelerated cosine similarity, for testing and prototyping
- **QdrantVectorStore** - Recommended for on-prem deployments
- **AzureAISearchVectorStore** - Azure-native deployments

### Reranker
- **CrossEncoderReranker** - Local cross-encoder model endpoint
- **CohereReranker** - Cohere Rerank API

## Resilience

- All HTTP providers use Polly v8 retry policies (3 attempts, exponential backoff + jitter)
- Batch embedding failures automatically fall back to sequential single-embed
- Vector store upserts are idempotent; duplicate chunk IDs overwrite
- Full `CancellationToken` propagation through the entire call chain

## Observability

- `System.Diagnostics.Activity` spans around embed, search, and upsert operations (OpenTelemetry compatible)
- `System.Diagnostics.Metrics` counters for documents ingested, chunks stored, queries executed, and query latency
- Source-generated `[LoggerMessage]` for high-performance structured logging in pipeline classes

## Building

```bash
dotnet build
dotnet test
```

## License

MIT
