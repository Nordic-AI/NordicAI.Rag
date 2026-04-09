using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Models;
using NordicAI.Rag.VectorStore.Options;
using Polly;
using Polly.Retry;

namespace NordicAI.Rag.VectorStore;

/// <summary>
/// Vector store backed by Azure AI Search. Designed for Azure-native deployments.
/// </summary>
#pragma warning disable CA1848, CA1873 // LoggerMessage perf -- suppressed: network I/O dominates
public sealed class AzureAISearchVectorStore : IVectorStore
{
    private readonly HttpClient _httpClient;
    private readonly AzureAISearchOptions _options;
    private readonly ILogger<AzureAISearchVectorStore> _logger;
    private readonly ResiliencePipeline _resilience;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public AzureAISearchVectorStore(
        HttpClient httpClient,
        IOptions<AzureAISearchOptions> options,
        ILogger<AzureAISearchVectorStore> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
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

        if (string.IsNullOrWhiteSpace(_options.Endpoint))
        {
            throw new ArgumentException("Azure AI Search endpoint is required.", nameof(options));
        }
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

        string url = $"{_options.Endpoint.TrimEnd('/')}/indexes/{_options.IndexName}" +
                     $"/docs/index?api-version={_options.ApiVersion}";

        var documents = chunks.Select(c => new Dictionary<string, object>
        {
            ["@search.action"] = "mergeOrUpload",
            ["id"] = c.Chunk.Id,
            ["documentId"] = c.Chunk.DocumentId,
            ["content"] = c.Chunk.Content,
            ["chunkIndex"] = c.Chunk.ChunkIndex,
            [_options.VectorFieldName] = c.Vector,
        }).ToList();

        var body = new { value = documents };

        await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = JsonContent.Create(body, options: JsonOpts);
            request.Headers.Add("api-key", _options.ApiKey);

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
        }, ct).ConfigureAwait(false);

        _logger.LogInformation("Upserted {Count} documents to Azure AI Search index {Index}",
            chunks.Count, _options.IndexName);
    }

    public async Task<IReadOnlyList<ScoredChunk>> SearchAsync(
        float[] queryVector, int topK, SearchFilter? filter = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(queryVector);

        string url = $"{_options.Endpoint.TrimEnd('/')}/indexes/{_options.IndexName}" +
                     $"/docs/search?api-version={_options.ApiVersion}";

        var body = new Dictionary<string, object>
        {
            ["vectorQueries"] = new[]
            {
                new
                {
                    kind = "vector",
                    vector = queryVector,
                    fields = _options.VectorFieldName,
                    k = topK,
                },
            },
            ["top"] = topK,
        };

        if (filter is not null)
        {
            string? filterExpr = BuildFilterExpression(filter);
            if (filterExpr is not null)
            {
                body["filter"] = filterExpr;
            }
        }

        return await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = JsonContent.Create(body, options: JsonOpts);
            request.Headers.Add("api-key", _options.ApiKey);

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var result = await response.Content
                .ReadFromJsonAsync<AzureSearchResponse>(JsonOpts, token)
                .ConfigureAwait(false);

            return (IReadOnlyList<ScoredChunk>)(result?.Value?
                .Select(r => new ScoredChunk(
                    new DocumentChunk(
                        Id: r.Id,
                        DocumentId: r.DocumentId ?? string.Empty,
                        Content: r.Content ?? string.Empty,
                        ChunkIndex: r.ChunkIndex,
                        Metadata: new Dictionary<string, object>()),
                    (float)(r.SearchScore ?? 0)))
                .ToList() ?? []);
        }, ct).ConfigureAwait(false);
    }

    public async Task DeleteByDocumentIdAsync(string documentId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);

        string searchUrl = $"{_options.Endpoint.TrimEnd('/')}/indexes/{_options.IndexName}" +
                           $"/docs/search?api-version={_options.ApiVersion}";
        string deleteUrl = $"{_options.Endpoint.TrimEnd('/')}/indexes/{_options.IndexName}" +
                           $"/docs/index?api-version={_options.ApiVersion}";

        int totalDeleted = 0;
        List<string> keysToDelete;

        // Page through all matching chunks since Azure AI Search caps results at 1000
        do
        {
            ct.ThrowIfCancellationRequested();

            var searchBody = new
            {
                filter = $"documentId eq '{EscapeODataString(documentId)}'",
                select = "id",
                top = 1000,
            };

            keysToDelete = await _resilience.ExecuteAsync(async token =>
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, searchUrl);
                request.Content = JsonContent.Create(searchBody, options: JsonOpts);
                request.Headers.Add("api-key", _options.ApiKey);

                using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                var result = await response.Content
                    .ReadFromJsonAsync<AzureSearchResponse>(JsonOpts, token)
                    .ConfigureAwait(false);

                return result?.Value?.Select(r => r.Id).ToList() ?? [];
            }, ct).ConfigureAwait(false);

            if (keysToDelete.Count == 0)
            {
                break;
            }

            var deleteBody = new
            {
                value = keysToDelete.Select(id => new Dictionary<string, object>
                {
                    ["@search.action"] = "delete",
                    ["id"] = id,
                }).ToList(),
            };

            await _resilience.ExecuteAsync(async token =>
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, deleteUrl);
                request.Content = JsonContent.Create(deleteBody, options: JsonOpts);
                request.Headers.Add("api-key", _options.ApiKey);

                using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
            }, ct).ConfigureAwait(false);

            totalDeleted += keysToDelete.Count;
        }
        while (keysToDelete.Count == 1000);

        if (totalDeleted > 0)
        {
            _logger.LogInformation("Deleted {Count} documents for {DocumentId} from Azure AI Search",
                totalDeleted, documentId);
        }
    }

    private static string? BuildFilterExpression(SearchFilter filter)
    {
        var clauses = new List<string>();

        if (filter.DocumentIds is { Count: > 0 } docIds)
        {
            var escaped = docIds.Select(id => $"'{EscapeODataString(id)}'");
            clauses.Add($"search.in(documentId, '{string.Join(",", escaped)}', ',')");
        }

        if (filter.MustMatch is { Count: > 0 } matches)
        {
            foreach (var (key, value) in matches)
            {
                if (!IsValidODataFieldName(key))
                {
                    throw new ArgumentException($"Invalid metadata key for OData filter: '{key}'");
                }

                clauses.Add($"{key} eq '{EscapeODataString(value.ToString() ?? string.Empty)}'");
            }
        }

        return clauses.Count > 0 ? string.Join(" and ", clauses) : null;
    }

    private static bool IsValidODataFieldName(string name)
    {
        return !string.IsNullOrEmpty(name)
            && name.All(c => char.IsLetterOrDigit(c) || c == '_')
            && char.IsLetter(name[0]);
    }

    private static string EscapeODataString(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }

    private sealed record AzureSearchResponse(
        [property: JsonPropertyName("value")] List<AzureSearchResult>? Value);

    private sealed record AzureSearchResult(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("documentId")] string? DocumentId,
        [property: JsonPropertyName("content")] string? Content,
        [property: JsonPropertyName("chunkIndex")] int ChunkIndex,
        [property: JsonPropertyName("@search.score")] double? SearchScore);
}
