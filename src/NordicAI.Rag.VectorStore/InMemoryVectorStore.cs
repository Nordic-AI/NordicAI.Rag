using System.Collections.Concurrent;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.VectorStore;

/// <summary>
/// Thread-safe in-memory vector store using cosine similarity search.
/// Intended for testing and prototyping — not suitable for production workloads.
/// </summary>
public sealed class InMemoryVectorStore : IVectorStore
{
    private readonly ConcurrentDictionary<string, EmbeddedChunk> _chunks = new();

    public Task UpsertAsync(EmbeddedChunk chunk, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        _chunks[chunk.Chunk.Id] = chunk;
        return Task.CompletedTask;
    }

    public Task UpsertBatchAsync(IReadOnlyList<EmbeddedChunk> chunks, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(chunks);

        foreach (var chunk in chunks)
        {
            ct.ThrowIfCancellationRequested();
            _chunks[chunk.Chunk.Id] = chunk;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ScoredChunk>> SearchAsync(
        float[] queryVector,
        int topK,
        SearchFilter? filter = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(queryVector);

        if (topK <= 0)
        {
            return Task.FromResult<IReadOnlyList<ScoredChunk>>([]);
        }

        var candidates = _chunks.Values.ToList().AsEnumerable();

        if (filter?.DocumentIds is { Count: > 0 } docIds)
        {
            var idSet = docIds.ToHashSet(StringComparer.Ordinal);
            candidates = candidates.Where(c => idSet.Contains(c.Chunk.DocumentId));
        }

        if (filter?.MustMatch is { Count: > 0 } mustMatch)
        {
            candidates = candidates.Where(c => MatchesFilter(c.Chunk.Metadata, mustMatch));
        }

        IReadOnlyList<ScoredChunk> results = candidates
            .Select(c => new ScoredChunk(
                c.Chunk,
                VectorMath.CosineSimilarity(queryVector, c.Vector)))
            .OrderByDescending(s => s.Score)
            .Take(topK)
            .ToList();

        return Task.FromResult(results);
    }

    public Task DeleteByDocumentIdAsync(string documentId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);

        var keysToRemove = _chunks
            .Where(kvp => kvp.Value.Chunk.DocumentId == documentId)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (string key in keysToRemove)
        {
            _chunks.TryRemove(key, out _);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Returns the total number of chunks currently stored.
    /// </summary>
    public int Count => _chunks.Count;

    private static bool MatchesFilter(
        IReadOnlyDictionary<string, object> metadata,
        IReadOnlyDictionary<string, object> mustMatch)
    {
        foreach (var (key, value) in mustMatch)
        {
            if (!metadata.TryGetValue(key, out var actual) || !Equals(actual, value))
            {
                return false;
            }
        }

        return true;
    }
}
