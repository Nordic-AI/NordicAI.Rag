using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Diagnostics;
using NordicAI.Rag.Core.Exceptions;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Core.Pipeline;

/// <summary>
/// Orchestrates the document ingestion workflow: chunk, embed, store.
/// </summary>
[PublicAPI]
public partial class IngestionPipeline(
    IDocumentChunker chunker,
    IEmbeddingProvider embedder,
    IVectorStore store,
    IRagMetrics metrics,
    ILogger<IngestionPipeline> logger)
{
    /// <summary>
    /// Ingests a single document through the full pipeline.
    /// </summary>
    public async Task<IngestionResult> IngestAsync(RawDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(document.Id);

        using var activity = RagActivitySource.StartIngestion(document.Id);

        // Remove existing chunks for this document to prevent stale duplicates on re-ingest
        await store.DeleteByDocumentIdAsync(document.Id, ct).ConfigureAwait(false);

        var chunks = new List<DocumentChunk>();
        await foreach (var chunk in chunker.ChunkAsync(document, ct).ConfigureAwait(false))
        {
            chunks.Add(chunk);
        }

        if (chunks.Count == 0)
        {
            LogZeroChunks(logger, document.Id);
            return new IngestionResult(document.Id, 0);
        }

        var texts = chunks.Select(c => c.Content).ToList();
        IReadOnlyList<float[]> vectors;

        try
        {
            vectors = await EmbedWithFallbackAsync(texts, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new RagProviderException(
                embedder.GetType().Name, "EmbedBatch",
                $"Embedding failed for document {document.Id}", ex);
        }

        var embedded = chunks
            .Zip(vectors, (chunk, vector) => new EmbeddedChunk(chunk, vector))
            .ToList();

        try
        {
            using var upsertActivity = RagActivitySource.StartVectorUpsert(embedded.Count);
            await store.UpsertBatchAsync(embedded, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new RagProviderException(
                store.GetType().Name, "UpsertBatch",
                $"Vector store upsert failed for document {document.Id}", ex);
        }

        metrics.RecordDocumentIngested(document.Id, embedded.Count);
        metrics.RecordChunksStored(embedded.Count);

        LogIngested(logger, document.Id, embedded.Count);

        activity?.SetTag("rag.ingest.chunk_count", embedded.Count);

        return new IngestionResult(document.Id, embedded.Count);
    }

    /// <summary>
    /// Attempts batch embedding first; falls back to sequential single-embed on failure.
    /// </summary>
    private async Task<IReadOnlyList<float[]>> EmbedWithFallbackAsync(
        List<string> texts, CancellationToken ct)
    {
        using var activity = RagActivitySource.StartEmbed(embedder.GetType().Name, texts.Count);

        try
        {
            return await embedder.EmbedBatchAsync(texts, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogBatchEmbedFailed(logger, ex, texts.Count);
        }

        var results = new float[texts.Count][];
        for (int i = 0; i < texts.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            results[i] = await embedder.EmbedAsync(texts[i], ct).ConfigureAwait(false);
        }

        return results;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Document {DocumentId} produced zero chunks")]
    private static partial void LogZeroChunks(ILogger logger, string documentId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Ingested document {DocumentId} into {ChunkCount} chunks")]
    private static partial void LogIngested(ILogger logger, string documentId, int chunkCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Batch embedding failed for {Count} texts, falling back to sequential")]
    private static partial void LogBatchEmbedFailed(ILogger logger, Exception ex, int count);
}
