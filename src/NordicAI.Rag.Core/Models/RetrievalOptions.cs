using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Models;

/// <summary>
/// Options controlling the retrieval pipeline behavior.
/// </summary>
/// <param name="TopK">Number of candidates to retrieve from the vector store.</param>
/// <param name="TopN">Number of results to return after reranking.</param>
/// <param name="MinScore">Minimum score threshold; results below this are discarded.</param>
/// <param name="Filter">Optional filter to constrain vector search.</param>
[PublicAPI]
public sealed record RetrievalOptions(
    int TopK = 20,
    int TopN = 5,
    float MinScore = 0.0f,
    SearchFilter? Filter = null);
