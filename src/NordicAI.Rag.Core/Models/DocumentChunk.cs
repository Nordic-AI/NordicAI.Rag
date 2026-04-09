using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Models;

/// <summary>
/// A segment of a document produced by an <see cref="Abstractions.IDocumentChunker"/>.
/// </summary>
/// <param name="Id">Unique identifier for this chunk.</param>
/// <param name="DocumentId">Identifier of the parent document.</param>
/// <param name="Content">Text content of this chunk.</param>
/// <param name="ChunkIndex">Zero-based position of this chunk within the parent document.</param>
/// <param name="Metadata">Metadata inherited from or augmented relative to the parent document.</param>
[PublicAPI]
public sealed record DocumentChunk(
    string Id,
    string DocumentId,
    string Content,
    int ChunkIndex,
    IReadOnlyDictionary<string, object> Metadata);
