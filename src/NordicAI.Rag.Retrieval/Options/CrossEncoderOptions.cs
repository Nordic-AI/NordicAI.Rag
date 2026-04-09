namespace NordicAI.Rag.Retrieval.Options;

/// <summary>
/// Configuration for the cross-encoder reranker.
/// </summary>
public sealed class CrossEncoderOptions
{
    /// <summary>Base URL of the cross-encoder model endpoint.</summary>
    public string BaseUrl { get; set; } = "http://localhost:8080";

    /// <summary>Model name or path.</summary>
    public string Model { get; set; } = "cross-encoder/ms-marco-MiniLM-L-6-v2";
}
