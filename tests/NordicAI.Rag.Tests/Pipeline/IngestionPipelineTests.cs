using Microsoft.Extensions.Logging.Abstractions;
using NordicAI.Rag.Chunking;
using NordicAI.Rag.Core.Models;
using NordicAI.Rag.Core.Pipeline;
using NordicAI.Rag.Tests.Stubs;
using NordicAI.Rag.VectorStore;

namespace NordicAI.Rag.Tests.Pipeline;

public class IngestionPipelineTests
{
    private static RawDocument MakeDocument(string content = "Hello world this is a test document with enough words") =>
        new("doc-1", content, "text/plain", new Dictionary<string, object>());

    private static IngestionPipeline CreatePipeline(
        InMemoryVectorStore? store = null)
    {
        var options = Microsoft.Extensions.Options.Options.Create(
            new ChunkerOptions { MaxTokens = 100, OverlapTokens = 0 });
        var chunker = new SlidingWindowChunker(options);
        var embedder = new InMemoryEmbeddingProvider(dimensions: 8);
        store ??= new InMemoryVectorStore();
        var metrics = new NullRagMetrics();
        var logger = NullLogger<IngestionPipeline>.Instance;

        return new IngestionPipeline(chunker, embedder, store, metrics, logger);
    }

    [Fact]
    public async Task IngestAsync_ReturnsCorrectDocumentId()
    {
        var pipeline = CreatePipeline();
        var result = await pipeline.IngestAsync(MakeDocument());

        Assert.Equal("doc-1", result.DocumentId);
    }

    [Fact]
    public async Task IngestAsync_ProducesChunksInStore()
    {
        var store = new InMemoryVectorStore();
        var pipeline = CreatePipeline(store);

        var result = await pipeline.IngestAsync(MakeDocument());

        Assert.True(result.ChunkCount > 0);
        Assert.Equal(result.ChunkCount, store.Count);
    }

    [Fact]
    public async Task IngestAsync_EmptyContent_ReturnsZeroChunks()
    {
        var pipeline = CreatePipeline();
        var result = await pipeline.IngestAsync(MakeDocument(content: ""));

        Assert.Equal(0, result.ChunkCount);
    }

    [Fact]
    public async Task IngestAsync_ChunksAreSearchable()
    {
        var store = new InMemoryVectorStore();
        var pipeline = CreatePipeline(store);
        var embedder = new InMemoryEmbeddingProvider(dimensions: 8);

        await pipeline.IngestAsync(MakeDocument());

        // Use the same embedder to create a query vector
        var queryVector = await embedder.EmbedAsync("Hello world");
        var results = await store.SearchAsync(queryVector, topK: 5);

        Assert.NotEmpty(results);
    }

    [Fact]
    public async Task IngestAsync_MultipleDocuments_AllStored()
    {
        var store = new InMemoryVectorStore();
        var pipeline = CreatePipeline(store);

        await pipeline.IngestAsync(new RawDocument("d1", "First doc content here", "text/plain", new Dictionary<string, object>()));
        await pipeline.IngestAsync(new RawDocument("d2", "Second doc content here", "text/plain", new Dictionary<string, object>()));

        Assert.True(store.Count >= 2);
    }

    [Fact]
    public async Task IngestAsync_CancellationToken_Respected()
    {
        var pipeline = CreatePipeline();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pipeline.IngestAsync(MakeDocument(), cts.Token));
    }
}
