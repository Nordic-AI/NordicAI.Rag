namespace NordicAI.Rag.Retrieval.Options;

/// <summary>
/// Configuration for the Cohere Rerank API reranker.
/// </summary>
public sealed class CohereRerankerOptions
{
    /// <summary>Cohere API key.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Rerank model to use. Default "rerank-english-v3.0".</summary>
    public string Model { get; set; } = "rerank-english-v3.0";

    /// <summary>Cohere API base URL.</summary>
    public string BaseUrl { get; set; } = "https://api.cohere.com/v1";
}
