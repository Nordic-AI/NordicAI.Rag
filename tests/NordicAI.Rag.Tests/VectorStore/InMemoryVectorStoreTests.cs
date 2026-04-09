using NordicAI.Rag.Core.Models;
using NordicAI.Rag.VectorStore;

namespace NordicAI.Rag.Tests.VectorStore;

public class InMemoryVectorStoreTests
{
    private static DocumentChunk MakeChunk(string id, string docId, string content = "test") =>
        new(id, docId, content, 0, new Dictionary<string, object>());

    private static EmbeddedChunk MakeEmbedded(string id, string docId, float[] vector) =>
        new(MakeChunk(id, docId), vector);

    [Fact]
    public async Task Upsert_StoresChunk()
    {
        var store = new InMemoryVectorStore();
        var chunk = MakeEmbedded("c1", "d1", [1f, 0f, 0f]);

        await store.UpsertAsync(chunk);

        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task UpsertBatch_StoresAllChunks()
    {
        var store = new InMemoryVectorStore();
        var chunks = new[]
        {
            MakeEmbedded("c1", "d1", [1f, 0f, 0f]),
            MakeEmbedded("c2", "d1", [0f, 1f, 0f]),
        };

        await store.UpsertBatchAsync(chunks);

        Assert.Equal(2, store.Count);
    }

    [Fact]
    public async Task Upsert_OverwritesDuplicateId()
    {
        var store = new InMemoryVectorStore();

        await store.UpsertAsync(MakeEmbedded("c1", "d1", [1f, 0f, 0f]));
        await store.UpsertAsync(MakeEmbedded("c1", "d1", [0f, 1f, 0f]));

        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task Search_ReturnsMostSimilar()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertBatchAsync(
        [
            MakeEmbedded("c1", "d1", [1f, 0f, 0f]),
            MakeEmbedded("c2", "d1", [0f, 1f, 0f]),
            MakeEmbedded("c3", "d1", [0.9f, 0.1f, 0f]),
        ]);

        var results = await store.SearchAsync([1f, 0f, 0f], topK: 2);

        Assert.Equal(2, results.Count);
        Assert.Equal("c1", results[0].Chunk.Id);
        Assert.True(results[0].Score > results[1].Score);
    }

    [Fact]
    public async Task Search_RespectsTopK()
    {
        var store = new InMemoryVectorStore();
        for (int i = 0; i < 10; i++)
        {
            float[] v = new float[3];
            v[i % 3] = 1f;
            await store.UpsertAsync(MakeEmbedded($"c{i}", "d1", v));
        }

        var results = await store.SearchAsync([1f, 0f, 0f], topK: 3);
        Assert.Equal(3, results.Count);
    }

    [Fact]
    public async Task Search_FiltersOnDocumentIds()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertBatchAsync(
        [
            MakeEmbedded("c1", "d1", [1f, 0f, 0f]),
            MakeEmbedded("c2", "d2", [1f, 0f, 0f]),
        ]);

        var filter = new SearchFilter(DocumentIds: ["d1"]);
        var results = await store.SearchAsync([1f, 0f, 0f], topK: 10, filter);

        Assert.Single(results);
        Assert.Equal("d1", results[0].Chunk.DocumentId);
    }

    [Fact]
    public async Task Search_FiltersOnMetadata()
    {
        var store = new InMemoryVectorStore();
        var meta1 = new Dictionary<string, object> { ["source"] = "wiki" };
        var meta2 = new Dictionary<string, object> { ["source"] = "email" };

        await store.UpsertAsync(new EmbeddedChunk(
            new DocumentChunk("c1", "d1", "content", 0, meta1), [1f, 0f, 0f]));
        await store.UpsertAsync(new EmbeddedChunk(
            new DocumentChunk("c2", "d1", "content", 1, meta2), [1f, 0f, 0f]));

        var filter = new SearchFilter(MustMatch: new Dictionary<string, object> { ["source"] = "wiki" });
        var results = await store.SearchAsync([1f, 0f, 0f], topK: 10, filter);

        Assert.Single(results);
        Assert.Equal("c1", results[0].Chunk.Id);
    }

    [Fact]
    public async Task DeleteByDocumentId_RemovesAllChunks()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertBatchAsync(
        [
            MakeEmbedded("c1", "d1", [1f, 0f, 0f]),
            MakeEmbedded("c2", "d1", [0f, 1f, 0f]),
            MakeEmbedded("c3", "d2", [0f, 0f, 1f]),
        ]);

        await store.DeleteByDocumentIdAsync("d1");

        Assert.Equal(1, store.Count);
        var results = await store.SearchAsync([0f, 0f, 1f], topK: 10);
        Assert.Single(results);
        Assert.Equal("d2", results[0].Chunk.DocumentId);
    }

    [Fact]
    public async Task Search_WithZeroTopK_ReturnsEmpty()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertAsync(MakeEmbedded("c1", "d1", [1f, 0f, 0f]));

        var results = await store.SearchAsync([1f, 0f, 0f], topK: 0);
        Assert.Empty(results);
    }

    [Fact]
    public async Task CosineSimilarity_IdenticalVectors_ScoreOne()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertAsync(MakeEmbedded("c1", "d1", [1f, 0f, 0f]));

        var results = await store.SearchAsync([1f, 0f, 0f], topK: 1);

        Assert.Single(results);
        Assert.Equal(1f, results[0].Score, precision: 5);
    }

    [Fact]
    public async Task CosineSimilarity_OrthogonalVectors_ScoreZero()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertAsync(MakeEmbedded("c1", "d1", [1f, 0f, 0f]));

        var results = await store.SearchAsync([0f, 1f, 0f], topK: 1);

        Assert.Single(results);
        Assert.Equal(0f, results[0].Score, precision: 5);
    }
}
