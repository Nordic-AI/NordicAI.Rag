namespace NordicAI.Rag.Embedding.Options;

/// <summary>
/// Configuration for the OpenAI embedding provider.
/// </summary>
public sealed class OpenAIEmbeddingOptions
{
    /// <summary>OpenAI API key.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Model name (e.g. "text-embedding-3-small"). Default "text-embedding-3-small".</summary>
    public string Model { get; set; } = "text-embedding-3-small";

    /// <summary>Vector dimensions produced by the model. Default 1536.</summary>
    public int Dimensions { get; set; } = 1536;

    /// <summary>Maximum number of texts per batch request. Default 16.</summary>
    public int MaxBatchSize { get; set; } = 16;

    /// <summary>Base URL override for OpenAI-compatible APIs. Default "https://api.openai.com/v1".</summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
}
