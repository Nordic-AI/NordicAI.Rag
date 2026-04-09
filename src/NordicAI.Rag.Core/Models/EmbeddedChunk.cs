using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Models;

/// <summary>
/// A document chunk paired with its dense vector embedding.
/// </summary>
/// <param name="Chunk">The source document chunk.</param>
/// <param name="Vector">The dense vector representation of the chunk content.</param>
[PublicAPI]
public sealed record EmbeddedChunk(
    DocumentChunk Chunk,
    float[] Vector);
