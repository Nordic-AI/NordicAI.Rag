namespace NordicAI.Rag.Core.Exceptions;

/// <summary>
/// Wraps exceptions thrown by external providers (embedding, vector store, reranker)
/// with the originating provider name and operation for structured logging.
/// </summary>
public class RagProviderException : RagPipelineException
{
    /// <summary>The name of the provider that threw the exception (e.g. "AzureOpenAI").</summary>
    public string ProviderName { get; }

    /// <summary>The operation that failed (e.g. "EmbedBatch", "Search").</summary>
    public string Operation { get; }

    public RagProviderException(string providerName, string operation, string message, Exception? innerException = null)
        : base(message, innerException ?? new InvalidOperationException(message))
    {
        ProviderName = providerName;
        Operation = operation;
    }
}
