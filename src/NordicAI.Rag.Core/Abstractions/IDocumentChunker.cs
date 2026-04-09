using JetBrains.Annotations;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Core.Abstractions;

/// <summary>
/// Splits a raw document into smaller chunks suitable for embedding.
/// </summary>
[PublicAPI]
public interface IDocumentChunker
{
    /// <summary>
    /// Asynchronously produces document chunks from a raw document.
    /// </summary>
    IAsyncEnumerable<DocumentChunk> ChunkAsync(
        RawDocument document,
        CancellationToken ct = default);
}
