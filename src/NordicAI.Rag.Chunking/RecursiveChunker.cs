using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Chunking;

/// <summary>
/// Recursively splits text using a priority-ordered list of separators.
/// Falls back to smaller separators when chunks exceed the token limit.
/// Good general-purpose fallback for mixed content.
/// </summary>
public sealed class RecursiveChunker : IDocumentChunker
{
    private static readonly string[] DefaultSeparators = ["\n\n", "\n", ". ", " "];

    private readonly ChunkerOptions _options;
    private readonly string[] _separators;

    public RecursiveChunker(IOptions<ChunkerOptions> options)
    {
        _options = options.Value;
        _separators = _options.Separators ?? DefaultSeparators;
    }

    public async IAsyncEnumerable<DocumentChunk> ChunkAsync(
        RawDocument document,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (string.IsNullOrWhiteSpace(document.Content))
        {
            yield break;
        }

        var rawChunks = SplitRecursive(document.Content, 0);
        var mergedChunks = MergeSmallChunks(rawChunks);

        int chunkIndex = 0;
        foreach (string chunk in mergedChunks)
        {
            ct.ThrowIfCancellationRequested();

            yield return new DocumentChunk(
                Id: $"{document.Id}:chunk:{chunkIndex}",
                DocumentId: document.Id,
                Content: chunk.Trim(),
                ChunkIndex: chunkIndex,
                Metadata: document.Metadata);
            chunkIndex++;
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    private List<string> SplitRecursive(string text, int separatorIndex)
    {
        if (TokenEstimator.EstimateTokenCount(text) <= _options.MaxTokens)
        {
            return [text];
        }

        if (separatorIndex >= _separators.Length)
        {
            // No more separators — force-split by token window
            return ForceSplit(text);
        }

        string separator = _separators[separatorIndex];
        var parts = text.Split(separator, StringSplitOptions.RemoveEmptyEntries);

        var results = new List<string>();
        foreach (string part in parts)
        {
            string trimmed = part.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                continue;
            }

            if (TokenEstimator.EstimateTokenCount(trimmed) <= _options.MaxTokens)
            {
                results.Add(trimmed);
            }
            else
            {
                results.AddRange(SplitRecursive(trimmed, separatorIndex + 1));
            }
        }

        return results;
    }

    private List<string> ForceSplit(string text)
    {
        string[] tokens = TokenEstimator.Tokenize(text);
        var results = new List<string>();
        int stride = Math.Max(1, _options.MaxTokens - _options.OverlapTokens);

        for (int start = 0; start < tokens.Length; start += stride)
        {
            int end = Math.Min(start + _options.MaxTokens, tokens.Length);
            results.Add(string.Join(' ', tokens[start..end]));

            if (end >= tokens.Length)
            {
                break;
            }
        }

        return results;
    }

    private List<string> MergeSmallChunks(List<string> chunks)
    {
        var merged = new List<string>();
        var buffer = new List<string>();
        int bufferTokens = 0;

        foreach (string chunk in chunks)
        {
            int chunkTokens = TokenEstimator.EstimateTokenCount(chunk);

            if (bufferTokens + chunkTokens > _options.MaxTokens && buffer.Count > 0)
            {
                merged.Add(string.Join(' ', buffer));
                buffer.Clear();
                bufferTokens = 0;
            }

            buffer.Add(chunk);
            bufferTokens += chunkTokens;
        }

        if (buffer.Count > 0)
        {
            merged.Add(string.Join(' ', buffer));
        }

        return merged;
    }
}
