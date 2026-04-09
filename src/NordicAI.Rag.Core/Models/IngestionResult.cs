using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Models;

/// <summary>
/// The result of ingesting a single document through the pipeline.
/// </summary>
/// <param name="DocumentId">The identifier of the ingested document.</param>
/// <param name="ChunkCount">Total number of chunks produced and stored.</param>
[PublicAPI]
public sealed record IngestionResult(string DocumentId, int ChunkCount);
