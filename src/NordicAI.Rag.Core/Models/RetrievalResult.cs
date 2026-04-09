using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Models;

/// <summary>
/// The result of a retrieval pipeline query.
/// </summary>
/// <param name="Query">The original natural-language query.</param>
/// <param name="Chunks">Ranked chunks matching the query.</param>
/// <param name="Elapsed">Wall-clock time for the full retrieval operation.</param>
[PublicAPI]
public sealed record RetrievalResult(
    string Query,
    IReadOnlyList<ScoredChunk> Chunks,
    TimeSpan Elapsed);
