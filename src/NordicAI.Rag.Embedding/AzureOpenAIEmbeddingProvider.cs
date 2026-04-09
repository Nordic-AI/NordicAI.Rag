using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Exceptions;
using NordicAI.Rag.Embedding.Options;
using NordicAI.Rag.Embedding.Resilience;
using Polly;

namespace NordicAI.Rag.Embedding;

/// <summary>
/// Embedding provider that calls the Azure OpenAI Embeddings API.
/// </summary>
public sealed class AzureOpenAIEmbeddingProvider : IEmbeddingProvider
{
    private readonly HttpClient _httpClient;
    private readonly AzureOpenAIEmbeddingOptions _options;
    private readonly ResiliencePipeline _resilience;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public AzureOpenAIEmbeddingProvider(HttpClient httpClient, IOptions<AzureOpenAIEmbeddingOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _resilience = ProviderResilience.CreateHttpPipeline();

        ValidateOptions();
    }

    public int Dimensions => _options.Dimensions;

    public async Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var results = await EmbedBatchCoreAsync([text], ct).ConfigureAwait(false);
        return results[0];
    }

    public async Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(texts);

        if (texts.Count == 0)
        {
            return [];
        }

        // Split into sub-batches respecting MaxBatchSize
        var allResults = new List<float[]>(texts.Count);
        for (int i = 0; i < texts.Count; i += _options.MaxBatchSize)
        {
            ct.ThrowIfCancellationRequested();
            int batchEnd = Math.Min(i + _options.MaxBatchSize, texts.Count);
            var batch = texts.Skip(i).Take(batchEnd - i).ToList();
            var results = await EmbedBatchCoreAsync(batch, ct).ConfigureAwait(false);
            allResults.AddRange(results);
        }

        return allResults;
    }

    private async Task<List<float[]>> EmbedBatchCoreAsync(
        IReadOnlyList<string> texts, CancellationToken ct)
    {
        string url = $"{_options.Endpoint.TrimEnd('/')}/openai/deployments/{_options.DeploymentName}" +
                     $"/embeddings?api-version={_options.ApiVersion}";

        var requestBody = new { input = texts };

        return await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = JsonContent.Create(requestBody, options: JsonOptions);

            if (!string.IsNullOrEmpty(_options.ApiKey))
            {
                request.Headers.Add("api-key", _options.ApiKey);
            }

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(JsonOptions, token)
                .ConfigureAwait(false);

            if (result?.Data is null || result.Data.Count == 0)
            {
                throw new RagProviderException("AzureOpenAI", "EmbedBatch", "Empty response from Azure OpenAI");
            }

            if (result.Data.Count != texts.Count)
            {
                throw new RagProviderException("AzureOpenAI", "EmbedBatch",
                    $"Expected {texts.Count} embeddings but received {result.Data.Count}");
            }

            return result.Data
                .OrderBy(d => d.Index)
                .Select(d => d.Embedding)
                .ToList();
        }, ct).ConfigureAwait(false);
    }

    private void ValidateOptions()
    {
        if (string.IsNullOrWhiteSpace(_options.Endpoint))
        {
            throw new ArgumentException("Azure OpenAI endpoint is required.", nameof(_options));
        }

        if (string.IsNullOrWhiteSpace(_options.DeploymentName))
        {
            throw new ArgumentException("Azure OpenAI deployment name is required.", nameof(_options));
        }
    }

    private sealed record EmbeddingResponse(List<EmbeddingData> Data);
    private sealed record EmbeddingData(int Index, float[] Embedding);
}
