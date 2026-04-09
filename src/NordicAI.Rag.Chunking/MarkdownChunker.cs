using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Chunking;

/// <summary>
/// Splits markdown documents on heading boundaries and code fences.
/// Sections that exceed the token limit are split further by paragraph.
/// Best for technical docs and wikis.
/// </summary>
public sealed partial class MarkdownChunker : IDocumentChunker
{
    private readonly ChunkerOptions _options;

    public MarkdownChunker(IOptions<ChunkerOptions> options)
    {
        _options = options.Value;
    }

    public async IAsyncEnumerable<DocumentChunk> ChunkAsync(
        RawDocument document,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var sections = SplitOnHeadings(document.Content);
        int chunkIndex = 0;

        foreach (string section in sections)
        {
            ct.ThrowIfCancellationRequested();

            string trimmed = section.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                continue;
            }

            int tokenCount = TokenEstimator.EstimateTokenCount(trimmed);
            if (tokenCount <= _options.MaxTokens)
            {
                yield return new DocumentChunk(
                    Id: $"{document.Id}:chunk:{chunkIndex}",
                    DocumentId: document.Id,
                    Content: trimmed,
                    ChunkIndex: chunkIndex,
                    Metadata: document.Metadata);
                chunkIndex++;
            }
            else
            {
                // Split oversized sections by paragraph, then by sliding window as fallback
                foreach (var subChunk in SplitOversizedSection(trimmed))
                {
                    ct.ThrowIfCancellationRequested();

                    yield return new DocumentChunk(
                        Id: $"{document.Id}:chunk:{chunkIndex}",
                        DocumentId: document.Id,
                        Content: subChunk,
                        ChunkIndex: chunkIndex,
                        Metadata: document.Metadata);
                    chunkIndex++;
                }
            }
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    private static List<string> SplitOnHeadings(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        // Split before markdown headings (# through ######) and code fences (```)
        var parts = HeadingOrFenceRegex().Split(text);
        return parts.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
    }

    private IEnumerable<string> SplitOversizedSection(string section)
    {
        // First try splitting by double newlines (paragraphs)
        var paragraphs = section.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);

        var buffer = new List<string>();
        int bufferTokens = 0;

        foreach (string paragraph in paragraphs)
        {
            string trimmed = paragraph.Trim();
            int pTokens = TokenEstimator.EstimateTokenCount(trimmed);

            if (bufferTokens + pTokens > _options.MaxTokens && buffer.Count > 0)
            {
                yield return string.Join("\n\n", buffer);
                buffer.Clear();
                bufferTokens = 0;
            }

            if (pTokens > _options.MaxTokens)
            {
                // Paragraph itself exceeds limit — fall back to word-level sliding window
                if (buffer.Count > 0)
                {
                    yield return string.Join("\n\n", buffer);
                    buffer.Clear();
                    bufferTokens = 0;
                }

                foreach (string window in SlidingWindowSplit(trimmed))
                {
                    yield return window;
                }
            }
            else
            {
                buffer.Add(trimmed);
                bufferTokens += pTokens;
            }
        }

        if (buffer.Count > 0)
        {
            yield return string.Join("\n\n", buffer);
        }
    }

    private IEnumerable<string> SlidingWindowSplit(string text)
    {
        string[] tokens = TokenEstimator.Tokenize(text);
        int stride = Math.Max(1, _options.MaxTokens - _options.OverlapTokens);

        for (int start = 0; start < tokens.Length; start += stride)
        {
            int end = Math.Min(start + _options.MaxTokens, tokens.Length);
            yield return string.Join(' ', tokens[start..end]);

            if (end >= tokens.Length)
            {
                break;
            }
        }
    }

    [GeneratedRegex(@"(?=^#{1,6}\s|\n#{1,6}\s|^```|\n```)", RegexOptions.Multiline)]
    private static partial Regex HeadingOrFenceRegex();
}
