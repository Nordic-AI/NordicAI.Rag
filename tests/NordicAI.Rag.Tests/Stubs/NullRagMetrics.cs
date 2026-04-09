using NordicAI.Rag.Core.Abstractions;

namespace NordicAI.Rag.Tests.Stubs;

/// <summary>
/// No-op metrics implementation for testing.
/// </summary>
internal sealed class NullRagMetrics : IRagMetrics
{
    public void RecordDocumentIngested(string documentId, int chunkCount) { }
    public void RecordChunksStored(int count) { }
    public void RecordQueryExecuted(TimeSpan elapsed, int resultCount) { }
}
