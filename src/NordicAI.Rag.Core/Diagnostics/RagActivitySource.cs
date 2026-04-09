using System.Diagnostics;

namespace NordicAI.Rag.Core.Diagnostics;

/// <summary>
/// Centralized <see cref="ActivitySource"/> for OpenTelemetry-compatible distributed tracing.
/// </summary>
internal static class RagActivitySource
{
    internal const string SourceName = "NordicAI.Rag";

    internal static readonly ActivitySource Source = new(SourceName, "0.1.0");

    internal static Activity? StartEmbed(string providerType, int count)
    {
        return Source.StartActivity("rag.embed")?
            .SetTag("rag.provider", providerType)
            .SetTag("rag.embed.count", count);
    }

    internal static Activity? StartVectorSearch(int topK)
    {
        return Source.StartActivity("rag.vector_search")?
            .SetTag("rag.search.top_k", topK);
    }

    internal static Activity? StartVectorUpsert(int count)
    {
        return Source.StartActivity("rag.vector_upsert")?
            .SetTag("rag.upsert.count", count);
    }

    internal static Activity? StartRerank(int candidateCount, int topN)
    {
        return Source.StartActivity("rag.rerank")?
            .SetTag("rag.rerank.candidates", candidateCount)
            .SetTag("rag.rerank.top_n", topN);
    }

    internal static Activity? StartIngestion(string documentId)
    {
        return Source.StartActivity("rag.ingest")?
            .SetTag("rag.document.id", documentId);
    }

    internal static Activity? StartRetrieval(string query)
    {
        return Source.StartActivity("rag.retrieve")?
            .SetTag("rag.query.length", query.Length);
    }
}
