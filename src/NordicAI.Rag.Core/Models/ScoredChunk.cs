using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Models;

/// <summary>
/// A document chunk annotated with a relevance score from vector search or reranking.
/// </summary>
/// <param name="Chunk">The matched document chunk.</param>
/// <param name="Score">Relevance score (higher is more relevant).</param>
[PublicAPI]
public sealed record ScoredChunk(DocumentChunk Chunk, float Score);
