using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Exceptions;
using NordicAI.Rag.Core.Models;
using NordicAI.Rag.VectorStore.Options;
using Polly;
using Polly.Retry;

namespace NordicAI.Rag.VectorStore;

/// <summary>
/// Vector store backed by Qdrant. Recommended for on-premises deployments.
/// </summary>
#pragma warning disable CA1848 // For performance, use LoggerMessage delegates -- suppressed: network I/O dominates
public sealed class QdrantVectorStore : IVectorStore
{
    private readonly HttpClient _httpClient;
    private readonly QdrantOptions _options;
    private readonly ILogger<QdrantVectorStore> _logger;
    private readonly ResiliencePipeline _resilience;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public QdrantVectorStore(
        HttpClient httpClient,
        IOptions<QdrantOptions> options,
        ILogger<QdrantVectorStore> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (string.IsNullOrWhiteSpace(_options.Host))
        {
            throw new ArgumentException("Qdrant host is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(_options.CollectionName))
        {
            throw new ArgumentException("Qdrant collection name is required.", nameof(options));
        }

        _resilience = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = TimeSpan.FromSeconds(1),
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(),
            })
            .Build();
    }

    public async Task UpsertAsync(EmbeddedChunk chunk, CancellationToken ct = default)
    {
        await UpsertBatchAsync([chunk], ct).ConfigureAwait(false);
    }

    public async Task UpsertBatchAsync(IReadOnlyList<EmbeddedChunk> chunks, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        if (chunks.Count == 0)
        {
            return;
        }

        string url = $"{_options.BaseUrl}/collections/{_options.CollectionName}/points";

        var points = chunks.Select(c => new
        {
            id = c.Chunk.Id,
            vector = c.Vector,
            payload = new Dictionary<string, object>(c.Chunk.Metadata)
            {
                ["documentId"] = c.Chunk.DocumentId,
                ["content"] = c.Chunk.Content,
                ["chunkIndex"] = c.Chunk.ChunkIndex,
            },
        }).ToList();

        var body = new { points };

        await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, url);
            request.Content = JsonContent.Create(body, options: JsonOpts);
            AddApiKey(request);

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
        }, ct).ConfigureAwait(false);

        _logger.LogInformation("Upserted {Count} points to Qdrant collection {Collection}",
            chunks.Count, _options.CollectionName);
    }

    public async Task<IReadOnlyList<ScoredChunk>> SearchAsync(
        float[] queryVector, int topK, SearchFilter? filter = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(queryVector);

        string url = $"{_options.BaseUrl}/collections/{_options.CollectionName}/points/search";

        var body = new Dictionary<string, object>
        {
            ["vector"] = queryVector,
            ["limit"] = topK,
            ["with_payload"] = true,
        };

        if (filter is not null)
        {
            body["filter"] = BuildQdrantFilter(filter);
        }

        return await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = JsonContent.Create(body, options: JsonOpts);
            AddApiKey(request);

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var result = await response.Content
                .ReadFromJsonAsync<QdrantSearchResponse>(JsonOpts, token)
                .ConfigureAwait(false);

            return (IReadOnlyList<ScoredChunk>)(result?.Result?
                .Select(r => new ScoredChunk(
                    new DocumentChunk(
                        Id: r.Id,
                        DocumentId: GetPayloadString(r.Payload, "documentId"),
                        Content: GetPayloadString(r.Payload, "content"),
                        ChunkIndex: GetPayloadInt(r.Payload, "chunkIndex"),
                        Metadata: r.Payload ?? new Dictionary<string, object>()),
                    (float)r.Score))
                .ToList() ?? []);
        }, ct).ConfigureAwait(false);
    }

    public async Task DeleteByDocumentIdAsync(string documentId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);

        string url = $"{_options.BaseUrl}/collections/{_options.CollectionName}/points/delete";

        var body = new
        {
            filter = new
            {
                must = new[]
                {
                    new { key = "documentId", match = new { value = documentId } },
                },
            },
        };

        await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = JsonContent.Create(body, options: JsonOpts);
            AddApiKey(request);

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
        }, ct).ConfigureAwait(false);

        _logger.LogInformation("Deleted points for document {DocumentId} from Qdrant", documentId);
    }

    private void AddApiKey(HttpRequestMessage request)
    {
        if (!string.IsNullOrEmpty(_options.ApiKey))
        {
            request.Headers.Add("api-key", _options.ApiKey);
        }
    }

    private static object BuildQdrantFilter(SearchFilter filter)
    {
        var must = new List<object>();

        if (filter.DocumentIds is { Count: > 0 } docIds)
        {
            must.Add(new { key = "documentId", match = new { any = docIds } });
        }

        if (filter.MustMatch is { Count: > 0 } matches)
        {
            foreach (var (key, value) in matches)
            {
                must.Add(new { key, match = new { value } });
            }
        }

        return new { must };
    }

    private static string GetPayloadString(Dictionary<string, object>? payload, string key)
    {
        if (payload is not null && payload.TryGetValue(key, out var value))
        {
            return value?.ToString() ?? string.Empty;
        }

        return string.Empty;
    }

    private static int GetPayloadInt(Dictionary<string, object>? payload, string key)
    {
        if (payload is not null && payload.TryGetValue(key, out var value))
        {
            if (value is JsonElement el && el.TryGetInt32(out int result))
            {
                return result;
            }
        }

        return 0;
    }

    private sealed record QdrantSearchResponse(List<QdrantSearchResult>? Result);

    private sealed record QdrantSearchResult(
        string Id,
        double Score,
        Dictionary<string, object>? Payload);
}
