using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Abstractions;

/// <summary>
/// Converts text into dense vector representations.
/// </summary>
[PublicAPI]
public interface IEmbeddingProvider
{
    /// <summary>
    /// Embeds a single text string into a dense vector.
    /// </summary>
    Task<float[]> EmbedAsync(string text, CancellationToken ct = default);

    /// <summary>
    /// Embeds multiple texts in a single batch call.
    /// </summary>
    Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts,
        CancellationToken ct = default);

    /// <summary>
    /// The dimensionality of vectors produced by this provider.
    /// </summary>
    int Dimensions { get; }
}
