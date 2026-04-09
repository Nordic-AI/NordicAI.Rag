using Microsoft.Extensions.Options;
using NordicAI.Rag.Chunking;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Tests.Chunking;

public class SlidingWindowChunkerTests
{
    private static RawDocument MakeDocument(string content) =>
        new("doc-1", content, "text/plain", new Dictionary<string, object>());

    private static SlidingWindowChunker CreateChunker(int maxTokens = 10, int overlap = 2)
    {
        var options = Microsoft.Extensions.Options.Options.Create(
            new ChunkerOptions { MaxTokens = maxTokens, OverlapTokens = overlap });
        return new SlidingWindowChunker(options);
    }

    [Fact]
    public async Task EmptyDocument_ProducesNoChunks()
    {
        var chunker = CreateChunker();
        var chunks = await CollectChunks(chunker, MakeDocument(""));
        Assert.Empty(chunks);
    }

    [Fact]
    public async Task ShortDocument_ProducesSingleChunk()
    {
        var chunker = CreateChunker(maxTokens: 100);
        var doc = MakeDocument("Hello world this is a test");
        var chunks = await CollectChunks(chunker, doc);

        Assert.Single(chunks);
        Assert.Equal("Hello world this is a test", chunks[0].Content);
        Assert.Equal(0, chunks[0].ChunkIndex);
        Assert.Equal("doc-1", chunks[0].DocumentId);
    }

    [Fact]
    public async Task LongDocument_ProducesOverlappingChunks()
    {
        // 20 words, max 10 tokens, overlap 2 => stride 8
        string content = string.Join(' ', Enumerable.Range(1, 20).Select(i => $"word{i}"));
        var chunker = CreateChunker(maxTokens: 10, overlap: 2);
        var chunks = await CollectChunks(chunker, MakeDocument(content));

        Assert.True(chunks.Count >= 2, $"Expected at least 2 chunks, got {chunks.Count}");

        // First chunk should have 10 words
        Assert.Equal(10, chunks[0].Content.Split(' ').Length);

        // Chunks should have sequential indices
        for (int i = 0; i < chunks.Count; i++)
        {
            Assert.Equal(i, chunks[i].ChunkIndex);
        }
    }

    [Fact]
    public async Task ChunkIds_ContainDocumentId()
    {
        var chunker = CreateChunker(maxTokens: 5);
        string content = string.Join(' ', Enumerable.Range(1, 15).Select(i => $"w{i}"));
        var chunks = await CollectChunks(chunker, MakeDocument(content));

        foreach (var chunk in chunks)
        {
            Assert.StartsWith("doc-1:chunk:", chunk.Id);
        }
    }

    [Fact]
    public async Task Metadata_IsPreserved()
    {
        var metadata = new Dictionary<string, object> { ["source"] = "test" };
        var doc = new RawDocument("doc-1", "hello world test", "text/plain", metadata);
        var chunker = CreateChunker(maxTokens: 100);
        var chunks = await CollectChunks(chunker, doc);

        Assert.Single(chunks);
        Assert.Equal("test", chunks[0].Metadata["source"]);
    }

    private static async Task<List<DocumentChunk>> CollectChunks(
        SlidingWindowChunker chunker, RawDocument doc)
    {
        var result = new List<DocumentChunk>();
        await foreach (var chunk in chunker.ChunkAsync(doc))
        {
            result.Add(chunk);
        }
        return result;
    }
}
