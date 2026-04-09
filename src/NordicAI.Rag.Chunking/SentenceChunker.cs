using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Chunking;

/// <summary>
/// Splits text on sentence boundaries and groups sentences into chunks
/// that do not exceed the configured token limit. Best for prose and legal text.
/// </summary>
public sealed partial class SentenceChunker : IDocumentChunker
{
    private readonly ChunkerOptions _options;

    public SentenceChunker(IOptions<ChunkerOptions> options)
    {
        _options = options.Value;
    }

    public async IAsyncEnumerable<DocumentChunk> ChunkAsync(
        RawDocument document,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var sentences = SplitSentences(document.Content);
        if (sentences.Count == 0)
        {
            yield break;
        }

        var currentTokens = 0;
        var currentSentences = new List<string>();
        int chunkIndex = 0;

        foreach (string sentence in sentences)
        {
            ct.ThrowIfCancellationRequested();

            int sentenceTokens = TokenEstimator.EstimateTokenCount(sentence);

            if (currentTokens + sentenceTokens > _options.MaxTokens && currentSentences.Count > 0)
            {
                yield return BuildChunk(document, currentSentences, chunkIndex);
                chunkIndex++;

                // Keep overlap: retain trailing sentences up to OverlapTokens
                TrimToOverlap(currentSentences, ref currentTokens);
            }

            currentSentences.Add(sentence);
            currentTokens += sentenceTokens;
        }

        if (currentSentences.Count > 0)
        {
            yield return BuildChunk(document, currentSentences, chunkIndex);
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    private void TrimToOverlap(List<string> sentences, ref int currentTokens)
    {
        int overlapTokens = 0;
        int keepFrom = sentences.Count;

        for (int i = sentences.Count - 1; i >= 0; i--)
        {
            int t = TokenEstimator.EstimateTokenCount(sentences[i]);
            if (overlapTokens + t > _options.OverlapTokens)
            {
                break;
            }

            overlapTokens += t;
            keepFrom = i;
        }

        var overlap = sentences.GetRange(keepFrom, sentences.Count - keepFrom);
        sentences.Clear();
        sentences.AddRange(overlap);
        currentTokens = overlapTokens;
    }

    private static DocumentChunk BuildChunk(RawDocument doc, List<string> sentences, int index)
    {
        string content = string.Join(' ', sentences);
        return new DocumentChunk(
            Id: $"{doc.Id}:chunk:{index}",
            DocumentId: doc.Id,
            Content: content,
            ChunkIndex: index,
            Metadata: doc.Metadata);
    }

    private static List<string> SplitSentences(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        // Split on sentence-ending punctuation followed by whitespace or end of string
        var parts = SentenceBoundaryRegex().Split(text);
        return parts
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
    }

    [GeneratedRegex(@"(?<=[.!?])\s+", RegexOptions.Compiled)]
    private static partial Regex SentenceBoundaryRegex();
}
