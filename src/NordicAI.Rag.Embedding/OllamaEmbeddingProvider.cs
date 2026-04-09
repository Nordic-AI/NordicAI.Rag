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
/// Embedding provider for locally hosted Ollama models.
/// </summary>
public sealed class OllamaEmbeddingProvider : IEmbeddingProvider
{
    private readonly HttpClient _httpClient;
    private readonly OllamaEmbeddingOptions _options;
    private readonly ResiliencePipeline _resilience;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public OllamaEmbeddingProvider(HttpClient httpClient, IOptions<OllamaEmbeddingOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _resilience = ProviderResilience.CreateHttpPipeline();

        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            throw new ArgumentException("Ollama base URL is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(_options.Model))
        {
            throw new ArgumentException("Ollama model name is required.", nameof(options));
        }
    }

    public int Dimensions => _options.Dimensions;

    public async Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var results = await EmbedCoreAsync([text], ct).ConfigureAwait(false);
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

        return await EmbedCoreAsync(texts, ct).ConfigureAwait(false);
    }

    private async Task<List<float[]>> EmbedCoreAsync(
        IReadOnlyList<string> texts, CancellationToken ct)
    {
        string url = $"{_options.BaseUrl.TrimEnd('/')}/api/embed";

        var requestBody = new { model = _options.Model, input = texts };

        return await _resilience.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = JsonContent.Create(requestBody, options: JsonOptions);

            using var response = await _httpClient.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<OllamaEmbedResponse>(JsonOptions, token)
                .ConfigureAwait(false);

            if (result?.Embeddings is null || result.Embeddings.Count == 0)
            {
                throw new RagProviderException("Ollama", "Embed", "Empty response from Ollama");
            }

            if (result.Embeddings.Count != texts.Count)
            {
                throw new RagProviderException("Ollama", "Embed",
                    $"Expected {texts.Count} embeddings but received {result.Embeddings.Count}");
            }

            return result.Embeddings;
        }, ct).ConfigureAwait(false);
    }

    private sealed record OllamaEmbedResponse(List<float[]> Embeddings);
}
