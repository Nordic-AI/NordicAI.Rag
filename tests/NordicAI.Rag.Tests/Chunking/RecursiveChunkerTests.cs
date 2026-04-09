using Microsoft.Extensions.Options;
using NordicAI.Rag.Chunking;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Tests.Chunking;

public class RecursiveChunkerTests
{
    private static RawDocument MakeDocument(string content) =>
        new("doc-1", content, "text/plain", new Dictionary<string, object>());

    private static RecursiveChunker CreateChunker(int maxTokens = 20, int overlap = 4)
    {
        var options = Microsoft.Extensions.Options.Options.Create(
            new ChunkerOptions { MaxTokens = maxTokens, OverlapTokens = overlap });
        return new RecursiveChunker(options);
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
        var doc = MakeDocument("Short content here.");
        var chunks = await CollectChunks(chunker, doc);

        Assert.Single(chunks);
    }

    [Fact]
    public async Task ParagraphBoundaries_Respected()
    {
        var chunker = CreateChunker(maxTokens: 10);
        string content = "First paragraph with words.\n\nSecond paragraph with words.\n\nThird paragraph with words.";
        var chunks = await CollectChunks(chunker, MakeDocument(content));

        Assert.True(chunks.Count >= 2, "Expected multiple chunks split on paragraph boundaries");
    }

    [Fact]
    public async Task AllChunks_WithinTokenLimit()
    {
        var chunker = CreateChunker(maxTokens: 8);
        string content = string.Join(' ', Enumerable.Range(1, 50).Select(i => $"word{i}"));
        var chunks = await CollectChunks(chunker, MakeDocument(content));

        foreach (var chunk in chunks)
        {
            int tokenCount = chunk.Content.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            Assert.True(tokenCount <= 8, $"Chunk has {tokenCount} tokens, expected <= 8");
        }
    }

    [Fact]
    public async Task CustomSeparators_AreUsed()
    {
        var options = Microsoft.Extensions.Options.Options.Create(
            new ChunkerOptions { MaxTokens = 5, OverlapTokens = 0, Separators = ["|"] });
        var chunker = new RecursiveChunker(options);

        var doc = MakeDocument("segment one words here extra|segment two words here extra|segment three words here extra");
        var chunks = await CollectChunks(chunker, doc);

        Assert.True(chunks.Count >= 2, $"Expected at least 2 chunks with custom separator, got {chunks.Count}");
    }

    private static async Task<List<DocumentChunk>> CollectChunks(
        RecursiveChunker chunker, RawDocument doc)
    {
        var result = new List<DocumentChunk>();
        await foreach (var chunk in chunker.ChunkAsync(doc))
        {
            result.Add(chunk);
        }
        return result;
    }
}
