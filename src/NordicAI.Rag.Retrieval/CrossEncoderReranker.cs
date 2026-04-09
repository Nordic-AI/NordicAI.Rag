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
/// Reranker that calls a locally hosted cross-encoder model endpoint.
/// Expects a REST API that accepts query-document pairs and returns relevance scores.
/// </summary>
#pragma warning disable CA1848 // For performance, use LoggerMessage delegates -- suppressed: network I/O dominates
public sealed class CrossEncoderReranker : IReranker
{
    private readonly HttpClient _httpClient;
    private readonly CrossEncoderOptions _options;
    private readonly ILogger<CrossEncoderReranker> _logger;
    private readonly ResiliencePipeline _resilience;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public CrossEncoderReranker(
        HttpClient httpClient,
        IOptions<CrossEncoderOptions> options,
        ILogger<CrossEncoderReranker> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            throw new ArgumentException("Cross-encoder base URL is required.", nameof(options));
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
            query,
            documents = candidates.Select(c => c.Chunk.Content).ToList(),
            model = _options.Model,
        };

        return await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = JsonContent.Create(requestBody, options: JsonOpts);

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var result = await response.Content
                .ReadFromJsonAsync<RerankResponse>(JsonOpts, token)
                .ConfigureAwait(false);

            if (result?.Results is null)
            {
                throw new RagProviderException("CrossEncoder", "Rerank", "Empty rerank response");
            }

            var reranked = result.Results
                .OrderByDescending(r => r.RelevanceScore)
                .Take(topN)
                .Select(r => new ScoredChunk(candidates[r.Index].Chunk, (float)r.RelevanceScore))
                .ToList();

            _logger.LogInformation(
                "Cross-encoder reranked {Candidates} candidates to {TopN} results",
                candidates.Count, reranked.Count);

            return (IReadOnlyList<ScoredChunk>)reranked;
        }, ct).ConfigureAwait(false);
    }

    private sealed record RerankResponse(List<RerankResult>? Results);
    private sealed record RerankResult(int Index, double RelevanceScore);
}
