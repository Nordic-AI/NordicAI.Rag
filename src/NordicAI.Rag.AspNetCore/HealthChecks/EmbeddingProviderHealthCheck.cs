using Microsoft.Extensions.Diagnostics.HealthChecks;
using NordicAI.Rag.Core.Abstractions;

namespace NordicAI.Rag.AspNetCore.HealthChecks;

/// <summary>
/// Health check that verifies the registered embedding provider is reachable
/// by embedding a short test string.
/// </summary>
public sealed class EmbeddingProviderHealthCheck(IEmbeddingProvider embedder) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var vector = await embedder.EmbedAsync("health check", cancellationToken).ConfigureAwait(false);

            return vector.Length == embedder.Dimensions
                ? HealthCheckResult.Healthy($"Embedding provider returned {vector.Length}-dimensional vector.")
                : HealthCheckResult.Degraded(
                    $"Expected {embedder.Dimensions} dimensions but got {vector.Length}.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy(
                "Embedding provider is unreachable.",
                exception: ex);
        }
    }
}
