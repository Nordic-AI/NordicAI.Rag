using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Exceptions;
using NordicAI.Rag.Core.Models;
using NordicAI.Rag.Retrieval.Options;
using Polly;
using Polly.Retry;

namespace NordicAI.Rag.Retrieval;

/// <summary>
/// Reranker that calls the Cohere Rerank API.
/// </summary>
#pragma warning disable CA1848 // For performance, use LoggerMessage delegates -- suppressed: network I/O dominates
public sealed class CohereReranker : IReranker
{
    private readonly HttpClient _httpClient;
    private readonly CohereRerankerOptions _options;
    private readonly ILogger<CohereReranker> _logger;
    private readonly ResiliencePipeline _resilience;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public CohereReranker(
        HttpClient httpClient,
        IOptions<CohereRerankerOptions> options,
        ILogger<CohereReranker> logger)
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

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new ArgumentException("Cohere API key is required.", nameof(options));
        }
    }

    public async Task<IReadOnlyList<ScoredChunk>> RerankAsync(
        string query,
        IReadOnlyList<ScoredChunk> candidates,
        int topN,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentNullException.ThrowIfNull(candidates);

        if (candidates.Count == 0)
        {
            return [];
        }

        string url = $"{_options.BaseUrl.TrimEnd('/')}/rerank";

        var requestBody = new
        {
            model = _options.Model,
            query,
            documents = candidates.Select(c => c.Chunk.Content).ToList(),
            top_n = topN,
        };

        return await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = JsonContent.Create(requestBody, options: JsonOpts);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var result = await response.Content
                .ReadFromJsonAsync<CohereRerankResponse>(JsonOpts, token)
                .ConfigureAwait(false);

            if (result?.Results is null)
            {
                throw new RagProviderException("Cohere", "Rerank", "Empty rerank response");
            }

            var reranked = result.Results
                .Select(r => new ScoredChunk(candidates[r.Index].Chunk, (float)r.RelevanceScore))
                .ToList();

            _logger.LogInformation(
                "Cohere reranked {Candidates} candidates to {TopN} results",
                candidates.Count, reranked.Count);

            return (IReadOnlyList<ScoredChunk>)reranked;
        }, ct).ConfigureAwait(false);
    }

    private sealed record CohereRerankResponse(List<CohereRerankResult>? Results);
    private sealed record CohereRerankResult(int Index, double RelevanceScore);
}
