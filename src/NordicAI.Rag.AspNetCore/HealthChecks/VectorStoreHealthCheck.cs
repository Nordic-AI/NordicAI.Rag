using Microsoft.Extensions.Diagnostics.HealthChecks;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Models;

namespace NordicAI.Rag.AspNetCore.HealthChecks;

/// <summary>
/// Health check that verifies connectivity to the registered vector store
/// by performing a lightweight search with a zero vector.
/// </summary>
public sealed class VectorStoreHealthCheck(IVectorStore store) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Perform a minimal search to verify connectivity
            await store.SearchAsync(
                queryVector: [0f],
                topK: 1,
                filter: null,
                ct: cancellationToken).ConfigureAwait(false);

            return HealthCheckResult.Healthy("Vector store is reachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy(
                "Vector store is unreachable.",
                exception: ex);
        }
    }
}
