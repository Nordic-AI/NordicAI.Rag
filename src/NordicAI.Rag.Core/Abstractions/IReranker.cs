using JetBrains.Annotations;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Core.Abstractions;

/// <summary>
/// Re-scores retrieved chunks against the original natural-language query.
/// </summary>
[PublicAPI]
public interface IReranker
{
    /// <summary>
    /// Reranks candidates by relevance to the query and returns the top N results.
    /// </summary>
    Task<IReadOnlyList<ScoredChunk>> RerankAsync(
        string query,
        IReadOnlyList<ScoredChunk> candidates,
        int topN,
        CancellationToken ct = default);
}
