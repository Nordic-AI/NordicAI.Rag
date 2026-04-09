using Polly;
using Polly.Retry;

namespace NordicAI.Rag.Embedding.Resilience;

/// <summary>
/// Shared resilience pipeline for HTTP-based embedding providers.
/// Retries transient failures with exponential backoff and jitter.
/// </summary>
internal static class ProviderResilience
{
    internal static ResiliencePipeline CreateHttpPipeline()
    {
        return new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = TimeSpan.FromSeconds(1),
                ShouldHandle = new PredicateBuilder()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>(ex => ex.InnerException is TimeoutException),
            })
            .Build();
    }
}
