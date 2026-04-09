using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Models;

/// <summary>
/// Represents an unprocessed document to be ingested into the RAG pipeline.
/// </summary>
/// <param name="Id">Unique identifier for the document.</param>
/// <param name="Content">Raw text content of the document.</param>
/// <param name="MimeType">MIME type of the source (e.g., "text/plain", "text/markdown").</param>
/// <param name="Metadata">Arbitrary key-value metadata associated with the document.</param>
[PublicAPI]
public sealed record RawDocument(
    string Id,
    string Content,
    string MimeType,
    IReadOnlyDictionary<string, object> Metadata);
