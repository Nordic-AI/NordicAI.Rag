using Microsoft.Extensions.Options;
using NordicAI.Rag.Chunking;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Tests.Chunking;

public class SentenceChunkerTests
{
    private static RawDocument MakeDocument(string content) =>
        new("doc-1", content, "text/plain", new Dictionary<string, object>());

    private static SentenceChunker CreateChunker(int maxTokens = 20, int overlap = 5)
    {
        var options = Microsoft.Extensions.Options.Options.Create(
            new ChunkerOptions { MaxTokens = maxTokens, OverlapTokens = overlap });
        return new SentenceChunker(options);
    }

    [Fact]
    public async Task EmptyDocument_ProducesNoChunks()
    {
        var chunker = CreateChunker();
        var chunks = await CollectChunks(chunker, MakeDocument(""));
        Assert.Empty(chunks);
    }

    [Fact]
    public async Task SingleSentence_ProducesSingleChunk()
    {
        var chunker = CreateChunker(maxTokens: 100);
        var doc = MakeDocument("This is a single sentence.");
        var chunks = await CollectChunks(chunker, doc);

        Assert.Single(chunks);
        Assert.Contains("single sentence", chunks[0].Content);
    }

    [Fact]
    public async Task MultipleSentences_GroupedWithinTokenLimit()
    {
        var chunker = CreateChunker(maxTokens: 5);
        var doc = MakeDocument("First sentence is here now. Second sentence is here now. Third sentence is here now.");
        var chunks = await CollectChunks(chunker, doc);

        Assert.True(chunks.Count >= 2, $"Expected at least 2 chunks for sentences exceeding token limit, got {chunks.Count}");
    }

    [Fact]
    public async Task ChunkIndices_AreSequential()
    {
        var chunker = CreateChunker(maxTokens: 8);
        var doc = MakeDocument("One sentence. Two sentence. Three sentence. Four sentence. Five sentence.");
        var chunks = await CollectChunks(chunker, doc);

        for (int i = 0; i < chunks.Count; i++)
        {
            Assert.Equal(i, chunks[i].ChunkIndex);
        }
    }

    private static async Task<List<DocumentChunk>> CollectChunks(
        SentenceChunker chunker, RawDocument doc)
    {
        var result = new List<DocumentChunk>();
        await foreach (var chunk in chunker.ChunkAsync(doc))
        {
            result.Add(chunk);
        }
        return result;
    }
}
