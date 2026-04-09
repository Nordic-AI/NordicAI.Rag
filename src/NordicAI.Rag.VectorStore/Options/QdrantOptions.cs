namespace NordicAI.Rag.VectorStore.Options;

/// <summary>
/// Configuration for the Qdrant vector store.
/// </summary>
public sealed class QdrantOptions
{
    /// <summary>Qdrant server host (e.g. "localhost").</summary>
    public string Host { get; set; } = "localhost";

    /// <summary>Qdrant HTTP API port. Default 6333.</summary>
    public int Port { get; set; } = 6333;

    /// <summary>Whether to use HTTPS. Default false.</summary>
    public bool UseTls { get; set; }

    /// <summary>API key for Qdrant Cloud authentication. Leave empty for local deployments.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Collection name to store document embeddings.</summary>
    public string CollectionName { get; set; } = "documents";

    internal string BaseUrl => $"{(UseTls ? "https" : "http")}://{Host}:{Port}";
}
