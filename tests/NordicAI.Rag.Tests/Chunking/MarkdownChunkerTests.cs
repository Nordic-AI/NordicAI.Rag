using Microsoft.Extensions.Options;
using NordicAI.Rag.Chunking;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Tests.Chunking;

public class MarkdownChunkerTests
{
    private static RawDocument MakeDocument(string content) =>
        new("doc-1", content, "text/markdown", new Dictionary<string, object>());

    private static MarkdownChunker CreateChunker(int maxTokens = 50)
    {
        var options = Microsoft.Extensions.Options.Options.Create(
            new ChunkerOptions { MaxTokens = maxTokens, OverlapTokens = 10 });
        return new MarkdownChunker(options);
    }

    [Fact]
    public async Task EmptyDocument_ProducesNoChunks()
    {
        var chunker = CreateChunker();
        var chunks = await CollectChunks(chunker, MakeDocument(""));
        Assert.Empty(chunks);
    }

    [Fact]
    public async Task SingleSection_ProducesSingleChunk()
    {
        var chunker = CreateChunker(maxTokens: 100);
        string md = "# Title\n\nSome content here.";
        var chunks = await CollectChunks(chunker, MakeDocument(md));

        Assert.Single(chunks);
        Assert.Contains("Title", chunks[0].Content);
    }

    [Fact]
    public async Task MultipleHeadings_SplitIntoSeparateChunks()
    {
        var chunker = CreateChunker(maxTokens: 20);
        string md = """
            # Section One

            Content for section one with enough words to fill.

            ## Section Two

            Content for section two with enough words to fill.
            """;

        var chunks = await CollectChunks(chunker, MakeDocument(md));
        Assert.True(chunks.Count >= 2, "Expected multiple chunks for multiple headings");
    }

    [Fact]
    public async Task OversizedSection_IsSplitFurther()
    {
        var chunker = CreateChunker(maxTokens: 10);
        string longSection = "# Big Section\n\n" + string.Join(' ', Enumerable.Range(1, 50).Select(i => $"word{i}"));

        var chunks = await CollectChunks(chunker, MakeDocument(longSection));
        Assert.True(chunks.Count > 1, "Oversized section should be split into multiple chunks");
    }

    private static async Task<List<DocumentChunk>> CollectChunks(
        MarkdownChunker chunker, RawDocument doc)
    {
        var result = new List<DocumentChunk>();
        await foreach (var chunk in chunker.ChunkAsync(doc))
        {
            result.Add(chunk);
        }
        return result;
    }
}
