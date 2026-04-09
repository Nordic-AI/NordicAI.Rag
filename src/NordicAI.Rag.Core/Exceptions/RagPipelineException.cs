namespace NordicAI.Rag.Core.Exceptions;

/// <summary>
/// Thrown when the RAG pipeline encounters an unrecoverable error during processing.
/// </summary>
public class RagPipelineException : Exception
{
    public RagPipelineException(string message)
        : base(message) { }

    public RagPipelineException(string message, Exception innerException)
        : base(message, innerException) { }
}
