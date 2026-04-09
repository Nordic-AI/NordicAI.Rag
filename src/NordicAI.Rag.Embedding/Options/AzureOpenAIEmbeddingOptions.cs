namespace NordicAI.Rag.Embedding.Options;

/// <summary>
/// Configuration for the Azure OpenAI embedding provider.
/// </summary>
public sealed class AzureOpenAIEmbeddingOptions
{
    /// <summary>Azure OpenAI resource endpoint (e.g. "https://my-resource.openai.azure.com/").</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Deployment name for the embedding model (e.g. "text-embedding-3-small").</summary>
    public string DeploymentName { get; set; } = string.Empty;

    /// <summary>API key for authentication. Leave empty if using managed identity.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>API version to use. Default "2024-02-01".</summary>
    public string ApiVersion { get; set; } = "2024-02-01";

    /// <summary>Vector dimensions produced by the model. Default 1536.</summary>
    public int Dimensions { get; set; } = 1536;

    /// <summary>Maximum number of texts per batch request. Default 16.</summary>
    public int MaxBatchSize { get; set; } = 16;
}
