namespace NordicAI.Rag.Embedding.Options;

/// <summary>
/// Configuration for the Ollama embedding provider.
/// </summary>
public sealed class OllamaEmbeddingOptions
{
    /// <summary>Ollama server base URL. Default "http://localhost:11434".</summary>
    public string BaseUrl { get; set; } = "http://localhost:11434";

    /// <summary>Model name to use for embeddings (e.g. "nomic-embed-text").</summary>
    public string Model { get; set; } = "nomic-embed-text";

    /// <summary>Vector dimensions produced by the model. Default 768.</summary>
    public int Dimensions { get; set; } = 768;
}
