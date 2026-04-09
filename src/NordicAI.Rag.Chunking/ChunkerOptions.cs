using JetBrains.Annotations;

namespace NordicAI.Rag.Chunking;

/// <summary>
/// Configuration options shared by all built-in chunking strategies.
/// </summary>
[PublicAPI]
public sealed record ChunkerOptions
{
    /// <summary>Maximum number of tokens per chunk. Default 512.</summary>
    public int MaxTokens { get; init; } = 512;

    /// <summary>Number of overlapping tokens between consecutive chunks. Default 64.</summary>
    public int OverlapTokens { get; init; } = 64;

    /// <summary>
    /// Custom separator strings to split on, in priority order.
    /// When null, the chunker uses its own defaults.
    /// </summary>
    public string[]? Separators { get; init; }
}
