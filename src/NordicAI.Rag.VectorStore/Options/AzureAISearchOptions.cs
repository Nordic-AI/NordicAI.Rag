namespace NordicAI.Rag.VectorStore.Options;

/// <summary>
/// Configuration for the Azure AI Search vector store.
/// </summary>
public sealed class AzureAISearchOptions
{
    /// <summary>Azure AI Search service endpoint (e.g. "https://my-search.search.windows.net").</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Admin or query API key.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Index name to use for document storage.</summary>
    public string IndexName { get; set; } = "documents";

    /// <summary>API version. Default "2024-07-01".</summary>
    public string ApiVersion { get; set; } = "2024-07-01";

    /// <summary>Name of the vector field in the index schema.</summary>
    public string VectorFieldName { get; set; } = "contentVector";
}
