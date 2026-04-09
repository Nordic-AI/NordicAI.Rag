using Microsoft.Extensions.Logging.Abstractions;
using NordicAI.Rag.Chunking;
using NordicAI.Rag.Core.Models;
using NordicAI.Rag.Core.Pipeline;
using NordicAI.Rag.Tests.Stubs;
using NordicAI.Rag.VectorStore;

namespace NordicAI.Rag.Tests.Pipeline;

public class RetrievalPipelineTests
{
    private static async Task<(RetrievalPipeline pipeline, InMemoryVectorStore store)> CreateSeededPipeline()
    {
        var store = new InMemoryVectorStore();
        var embedder = new InMemoryEmbeddingProvider(dimensions: 8);
        var metrics = new NullRagMetrics();

        // Seed the store via ingestion
        var chunkerOpts = Microsoft.Extensions.Options.Options.Create(
            new ChunkerOptions { MaxTokens = 100, OverlapTokens = 0 });
        var chunker = new SlidingWindowChunker(chunkerOpts);
        var ingestion = new IngestionPipeline(
            chunker, embedder, store, metrics, NullLogger<IngestionPipeline>.Instance);

        await ingestion.IngestAsync(
            new RawDocument("d1", "Machine learning is a subset of artificial intelligence",
                "text/plain", new Dictionary<string, object>()));
        await ingestion.IngestAsync(
            new RawDocument("d2", "Natural language processing enables text understanding",
                "text/plain", new Dictionary<string, object>()));

        var retrieval = new RetrievalPipeline(
            embedder, store, metrics, NullLogger<RetrievalPipeline>.Instance);

        return (retrieval, store);
    }

    [Fact]
    public async Task RetrieveAsync_ReturnsResults()
    {
        var (pipeline, _) = await CreateSeededPipeline();

        var result = await pipeline.RetrieveAsync("machine learning");

        Assert.NotEmpty(result.Chunks);
        Assert.Equal("machine learning", result.Query);
        Assert.True(result.Elapsed > TimeSpan.Zero);
    }

    [Fact]
    public async Task RetrieveAsync_RespectsTopN()
    {
        var (pipeline, _) = await CreateSeededPipeline();
        var options = new RetrievalOptions(TopK: 10, TopN: 1);

        var result = await pipeline.RetrieveAsync("machine learning", options);

        Assert.Single(result.Chunks);
    }

    [Fact]
    public async Task RetrieveAsync_DefaultOptions_Work()
    {
        var (pipeline, _) = await CreateSeededPipeline();

        var result = await pipeline.RetrieveAsync("test query");

        Assert.NotNull(result);
    }

    [Fact]
    public async Task RetrieveAsync_MinScore_FiltersLowScores()
    {
        var (pipeline, _) = await CreateSeededPipeline();
        var options = new RetrievalOptions(MinScore: 0.99f);

        var result = await pipeline.RetrieveAsync("completely unrelated query", options);

        // With a very high min score threshold, we may get fewer or no results
        Assert.True(result.Chunks.All(c => c.Score >= 0.99f));
    }

    [Fact]
    public async Task RetrieveAsync_WithFilter_RestrictsDocuments()
    {
        var (pipeline, _) = await CreateSeededPipeline();
        var options = new RetrievalOptions(
            Filter: new SearchFilter(DocumentIds: ["d1"]));

        var result = await pipeline.RetrieveAsync("machine learning", options);

        Assert.All(result.Chunks, c => Assert.Equal("d1", c.Chunk.DocumentId));
    }

    [Fact]
    public async Task RetrieveAsync_NullQuery_Throws()
    {
        var (pipeline, _) = await CreateSeededPipeline();

        await Assert.ThrowsAsync<ArgumentException>(
            () => pipeline.RetrieveAsync("", new RetrievalOptions()));
    }

    [Fact]
    public async Task FullPipeline_IngestThenRetrieve()
    {
        var store = new InMemoryVectorStore();
        var embedder = new InMemoryEmbeddingProvider(dimensions: 8);
        var metrics = new NullRagMetrics();

        var chunkerOpts = Microsoft.Extensions.Options.Options.Create(
            new ChunkerOptions { MaxTokens = 50, OverlapTokens = 10 });
        var chunker = new SlidingWindowChunker(chunkerOpts);

        // Ingest
        var ingestion = new IngestionPipeline(
            chunker, embedder, store, metrics, NullLogger<IngestionPipeline>.Instance);

        var ingestionResult = await ingestion.IngestAsync(
            new RawDocument("doc-test", "The quick brown fox jumps over the lazy dog",
                "text/plain", new Dictionary<string, object> { ["source"] = "test" }));

        Assert.True(ingestionResult.ChunkCount > 0);

        // Retrieve
        var retrieval = new RetrievalPipeline(
            embedder, store, metrics, NullLogger<RetrievalPipeline>.Instance);

        var retrievalResult = await retrieval.RetrieveAsync("quick brown fox");

        Assert.NotEmpty(retrievalResult.Chunks);
        Assert.Equal("quick brown fox", retrievalResult.Query);
    }
}
