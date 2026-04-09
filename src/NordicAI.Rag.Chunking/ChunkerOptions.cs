using JetBrains.Annotations;

namespace NordicAI.Rag.Chunking;

/// <summary>
/// Configuration options shared by all built-in chunking strategies.
/// </summary>
[PublicAPI]
public sealed record ChunkerOptions
{
    /// <summary>Maximum number of tokens per chunk. Must be greater than zero. Default 512.</summary>
    public int MaxTokens
    {
        get => _maxTokens;
        init => _maxTokens = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(MaxTokens), "MaxTokens must be greater than zero.");
    }

    /// <summary>Number of overlapping tokens between consecutive chunks. Must be non-negative and less than MaxTokens. Default 64.</summary>
    public int OverlapTokens
    {
        get => _overlapTokens;
        init => _overlapTokens = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(OverlapTokens), "OverlapTokens must be non-negative.");
    }

    private readonly int _maxTokens = 512;
    private readonly int _overlapTokens = 64;

    /// <summary>
    /// Custom separator strings to split on, in priority order.
    /// When null, the chunker uses its own defaults.
    /// </summary>
    public string[]? Separators { get; init; }
}
