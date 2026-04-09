using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Chunking;

/// <summary>
/// Splits text into fixed-size overlapping windows measured in tokens.
/// Safe general-purpose default for arbitrary text.
/// </summary>
public sealed class SlidingWindowChunker : IDocumentChunker
{
    private readonly ChunkerOptions _options;

    public SlidingWindowChunker(IOptions<ChunkerOptions> options)
    {
        _options = options.Value;
    }

    public async IAsyncEnumerable<DocumentChunk> ChunkAsync(
        RawDocument document,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        string[] tokens = TokenEstimator.Tokenize(document.Content);
        if (tokens.Length == 0)
        {
            yield break;
        }

        int stride = Math.Max(1, _options.MaxTokens - _options.OverlapTokens);
        int chunkIndex = 0;

        for (int start = 0; start < tokens.Length; start += stride)
        {
            ct.ThrowIfCancellationRequested();

            int end = Math.Min(start + _options.MaxTokens, tokens.Length);
            string content = string.Join(' ', tokens[start..end]);

            yield return new DocumentChunk(
                Id: $"{document.Id}:chunk:{chunkIndex}",
                DocumentId: document.Id,
                Content: content,
                ChunkIndex: chunkIndex,
                Metadata: document.Metadata);

            chunkIndex++;

            if (end >= tokens.Length)
            {
                break;
            }
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }
}
