using JetBrains.Annotations;
using Microsoft.Extensions.DependencyInjection;

namespace NordicAI.Rag.AspNetCore;

/// <summary>
/// Extension methods for registering the RAG pipeline with <see cref="IServiceCollection"/>.
/// </summary>
[PublicAPI]
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds and configures the RAG pipeline services.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="configure">A delegate to configure pipeline components using the fluent builder.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddRagPipeline(
        this IServiceCollection services,
        Action<RagPipelineBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new RagPipelineBuilder(services);
        configure(builder);

        return services;
    }
}
