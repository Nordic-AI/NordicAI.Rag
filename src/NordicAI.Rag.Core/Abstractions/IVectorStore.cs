using JetBrains.Annotations;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Core.Abstractions;

/// <summary>
/// Stores and searches embedded document chunks using vector similarity.
/// </summary>
[PublicAPI]
public interface IVectorStore
{
    /// <summary>
    /// Inserts or updates a single embedded chunk. Duplicate IDs are overwritten.
    /// </summary>
    Task UpsertAsync(EmbeddedChunk chunk, CancellationToken ct = default);

    /// <summary>
    /// Inserts or updates a batch of embedded chunks. Duplicate IDs are overwritten.
    /// </summary>
    Task UpsertBatchAsync(IReadOnlyList<EmbeddedChunk> chunks, CancellationToken ct = default);

    /// <summary>
    /// Searches the store for chunks most similar to the given query vector.
    /// </summary>
    Task<IReadOnlyList<ScoredChunk>> SearchAsync(
        float[] queryVector,
        int topK,
        SearchFilter? filter = null,
        CancellationToken ct = default);

    /// <summary>
    /// Deletes all chunks belonging to the specified document.
    /// </summary>
    Task DeleteByDocumentIdAsync(string documentId, CancellationToken ct = default);
}
