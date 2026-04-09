using System.Diagnostics;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Diagnostics;
using NordicAI.Rag.Core.Exceptions;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.Core.Pipeline;

/// <summary>
/// Orchestrates the retrieval workflow: embed query, search, optionally rerank.
/// </summary>
[PublicAPI]
public partial class RetrievalPipeline(
    IEmbeddingProvider embedder,
    IVectorStore store,
    IRagMetrics metrics,
    ILogger<RetrievalPipeline> logger,
    IReranker? reranker = null)
{
    /// <summary>
    /// Retrieves the most relevant chunks for a natural-language query.
    /// </summary>
    public async Task<RetrievalResult> RetrieveAsync(
        string query,
        RetrievalOptions? options = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        options ??= new RetrievalOptions();

        if (options.TopK <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "TopK must be greater than zero.");
        }

        if (options.TopN <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "TopN must be greater than zero.");
        }

        using var activity = RagActivitySource.StartRetrieval(query);
        var sw = Stopwatch.StartNew();

        float[] queryVector;
        try
        {
            using var embedActivity = RagActivitySource.StartEmbed(embedder.GetType().Name, 1);
            queryVector = await embedder.EmbedAsync(query, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new RagProviderException(
                embedder.GetType().Name, "Embed",
                "Failed to embed query", ex);
        }

        IReadOnlyList<ScoredChunk> candidates;
        try
        {
            using var searchActivity = RagActivitySource.StartVectorSearch(options.TopK);
            candidates = await store.SearchAsync(queryVector, options.TopK, options.Filter, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new RagProviderException(
                store.GetType().Name, "Search",
                "Vector search failed", ex);
        }

        IReadOnlyList<ScoredChunk> ranked = candidates;
        if (reranker is not null && candidates.Count > 0)
        {
            try
            {
                using var rerankActivity = RagActivitySource.StartRerank(candidates.Count, options.TopN);
                ranked = await reranker.RerankAsync(query, candidates, options.TopN, ct)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogRerankFailed(logger, ex);
            }
        }

        var filtered = options.MinScore > 0
            ? ranked.Where(c => c.Score >= options.MinScore).ToList()
            : ranked;

        var final = reranker is null
            ? filtered.Take(options.TopN).ToList()
            : filtered;

        sw.Stop();
        metrics.RecordQueryExecuted(sw.Elapsed, final.Count);

        LogRetrieved(logger, final.Count, sw.Elapsed.TotalMilliseconds);

        activity?.SetTag("rag.retrieve.result_count", final.Count);

        return new RetrievalResult(query, final, sw.Elapsed);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reranking failed, returning unranked candidates")]
    private static partial void LogRerankFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Retrieved {ResultCount} chunks for query in {ElapsedMs:F1}ms")]
    private static partial void LogRetrieved(ILogger logger, int resultCount, double elapsedMs);
}
