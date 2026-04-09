using System.Numerics;
using System.Runtime.InteropServices;

namespace NordicAI.Rag.VectorStore;

/// <summary>
/// SIMD-accelerated vector similarity computations.
/// </summary>
internal static class VectorMath
{
    /// <summary>
    /// Computes cosine similarity between two vectors of equal length.
    /// Returns 0 when either vector has zero magnitude.
    /// </summary>
    internal static float CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("Vectors must be the same length.");
        }

        if (a.Length == 0)
        {
            return 0f;
        }

        float dot = 0f, normA = 0f, normB = 0f;

        // Use SIMD when available
        if (Vector.IsHardwareAccelerated && a.Length >= Vector<float>.Count)
        {
            var spanA = MemoryMarshal.Cast<float, Vector<float>>(a);
            var spanB = MemoryMarshal.Cast<float, Vector<float>>(b);

            var dotVec = Vector<float>.Zero;
            var normAVec = Vector<float>.Zero;
            var normBVec = Vector<float>.Zero;

            for (int i = 0; i < spanA.Length; i++)
            {
                dotVec += spanA[i] * spanB[i];
                normAVec += spanA[i] * spanA[i];
                normBVec += spanB[i] * spanB[i];
            }

            dot = Vector.Sum(dotVec);
            normA = Vector.Sum(normAVec);
            normB = Vector.Sum(normBVec);

            // Handle remaining elements
            int processed = spanA.Length * Vector<float>.Count;
            for (int i = processed; i < a.Length; i++)
            {
                dot += a[i] * b[i];
                normA += a[i] * a[i];
                normB += b[i] * b[i];
            }
        }
        else
        {
            for (int i = 0; i < a.Length; i++)
            {
                dot += a[i] * b[i];
                normA += a[i] * a[i];
                normB += b[i] * b[i];
            }
        }

        float denominator = MathF.Sqrt(normA) * MathF.Sqrt(normB);
        return denominator == 0f ? 0f : dot / denominator;
    }
}
