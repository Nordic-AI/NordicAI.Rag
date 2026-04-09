using NordicAI.Rag.Core.Abstractions;

namespace NordicAI.Rag.Tests.Stubs;

/// <summary>
/// Deterministic embedding provider for testing. Produces vectors by hashing the input text,
/// so the same input always yields the same vector.
/// </summary>
internal sealed class InMemoryEmbeddingProvider : IEmbeddingProvider
{
    public int Dimensions { get; }

    internal InMemoryEmbeddingProvider(int dimensions = 8)
    {
        Dimensions = dimensions;
    }

    public Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
    {
        return Task.FromResult(HashToVector(text));
    }

    public Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        IReadOnlyList<float[]> results = texts.Select(HashToVector).ToList();
        return Task.FromResult(results);
    }

    /// <summary>
    /// Creates a deterministic unit vector from the text's hash code.
    /// Distributes hash bits across dimensions for basic directional variation.
    /// </summary>
    private float[] HashToVector(string text)
    {
        int hash = GetDeterministicHash(text);
        var vector = new float[Dimensions];

        for (int i = 0; i < Dimensions; i++)
        {
            // Use different bits/shifts of the hash for each dimension
            vector[i] = ((hash >> (i % 32)) & 0xFF) / 255f;
        }

        // Normalize to unit vector
        float magnitude = 0f;
        for (int i = 0; i < Dimensions; i++)
        {
            magnitude += vector[i] * vector[i];
        }

        magnitude = MathF.Sqrt(magnitude);
        if (magnitude > 0f)
        {
            for (int i = 0; i < Dimensions; i++)
            {
                vector[i] /= magnitude;
            }
        }

        return vector;
    }

    /// <summary>
    /// Platform-stable hash (System.String.GetHashCode is randomized per-process).
    /// </summary>
    private static int GetDeterministicHash(string text)
    {
        unchecked
        {
            int hash = 17;
            foreach (char c in text)
            {
                hash = hash * 31 + c;
            }
            return hash;
        }
    }
}
