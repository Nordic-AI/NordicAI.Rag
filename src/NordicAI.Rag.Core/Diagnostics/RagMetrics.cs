using System.Diagnostics.Metrics;
using NordicAI.Rag.Core.Abstractions;

namespace NordicAI.Rag.Core.Diagnostics;

/// <summary>
/// Default <see cref="IRagMetrics"/> implementation backed by <see cref="System.Diagnostics.Metrics"/>.
/// </summary>
public sealed class RagMetrics : IRagMetrics
{
    internal const string MeterName = "NordicAI.Rag";

    private static readonly Meter Meter = new(MeterName, "0.1.0");

    private static readonly Counter<long> DocumentsIngested =
        Meter.CreateCounter<long>("rag.documents.ingested", "documents", "Total documents ingested");

    private static readonly Counter<long> ChunksStored =
        Meter.CreateCounter<long>("rag.chunks.stored", "chunks", "Total chunks stored");

    private static readonly Counter<long> QueriesExecuted =
        Meter.CreateCounter<long>("rag.queries.executed", "queries", "Total retrieval queries executed");

    private static readonly Histogram<double> QueryLatency =
        Meter.CreateHistogram<double>("rag.query.latency", "ms", "Retrieval query latency in milliseconds");

    public void RecordDocumentIngested(string documentId, int chunkCount)
    {
        DocumentsIngested.Add(1);
    }

    public void RecordChunksStored(int count)
    {
        ChunksStored.Add(count);
    }

    public void RecordQueryExecuted(TimeSpan elapsed, int resultCount)
    {
        QueriesExecuted.Add(1);
        QueryLatency.Record(elapsed.TotalMilliseconds);
    }
}
