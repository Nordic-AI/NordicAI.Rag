using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Abstractions;

/// <summary>
/// Emits operational metrics for the RAG pipeline.
/// </summary>
[PublicAPI]
public interface IRagMetrics
{
    /// <summary>Records that a document was successfully ingested.</summary>
    void RecordDocumentIngested(string documentId, int chunkCount);

    /// <summary>Records the number of chunks persisted to the vector store.</summary>
    void RecordChunksStored(int count);

    /// <summary>Records a completed retrieval query with timing and result count.</summary>
    void RecordQueryExecuted(TimeSpan elapsed, int resultCount);
}
