using JetBrains.Annotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Diagnostics;
using NordicAI.Rag.Core.Pipeline;

namespace NordicAI.Rag.AspNetCore;

/// <summary>
/// Fluent builder for configuring the RAG pipeline components in a DI container.
/// </summary>
[PublicAPI]
public sealed class RagPipelineBuilder
{
    private static readonly TimeSpan DefaultHttpTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The underlying service collection being configured.
    /// </summary>
    public IServiceCollection Services { get; }

    internal RagPipelineBuilder(IServiceCollection services)
    {
        Services = services;

        // Register pipeline classes
        services.TryAddScoped<IngestionPipeline>();
        services.TryAddScoped<RetrievalPipeline>();

        // Register default metrics
        services.TryAddSingleton<IRagMetrics, RagMetrics>();
    }

    /// <summary>
    /// Registers a document chunker implementation with optional configuration.
    /// </summary>
    public RagPipelineBuilder UseChunker<TChunker>(Action<object>? configure = null)
        where TChunker : class, IDocumentChunker
    {
        Services.AddSingleton<IDocumentChunker, TChunker>();
        return this;
    }

    /// <summary>
    /// Registers an embedding provider that requires an HttpClient, along with its options.
    /// Uses IHttpClientFactory to manage HttpClient lifetime and prevent socket exhaustion.
    /// </summary>
    public RagPipelineBuilder UseEmbedder<TProvider, TOptions>(Action<TOptions>? configure = null)
        where TProvider : class, IEmbeddingProvider
        where TOptions : class
    {
        if (configure is not null)
        {
            Services.Configure(configure);
        }

        Services.AddHttpClient<IEmbeddingProvider, TProvider>(client =>
        {
            client.Timeout = DefaultHttpTimeout;
        });

        return this;
    }

    /// <summary>
    /// Registers an embedding provider without additional options.
    /// </summary>
    public RagPipelineBuilder UseEmbedder<TProvider>()
        where TProvider : class, IEmbeddingProvider
    {
        Services.AddSingleton<IEmbeddingProvider, TProvider>();
        return this;
    }

    /// <summary>
    /// Registers a vector store that requires an HttpClient, along with its options.
    /// Uses IHttpClientFactory to manage HttpClient lifetime and prevent socket exhaustion.
    /// </summary>
    public RagPipelineBuilder UseVectorStore<TStore, TOptions>(Action<TOptions>? configure = null)
        where TStore : class, IVectorStore
        where TOptions : class
    {
        if (configure is not null)
        {
            Services.Configure(configure);
        }

        Services.AddHttpClient<IVectorStore, TStore>(client =>
        {
            client.Timeout = DefaultHttpTimeout;
        });

        return this;
    }

    /// <summary>
    /// Registers a vector store without additional options (e.g. InMemoryVectorStore).
    /// </summary>
    public RagPipelineBuilder UseVectorStore<TStore>()
        where TStore : class, IVectorStore
    {
        Services.AddSingleton<IVectorStore, TStore>();
        return this;
    }

    /// <summary>
    /// Registers a reranker that requires an HttpClient, along with its options.
    /// Uses IHttpClientFactory to manage HttpClient lifetime and prevent socket exhaustion.
    /// </summary>
    public RagPipelineBuilder UseReranker<TReranker, TOptions>(Action<TOptions>? configure = null)
        where TReranker : class, IReranker
        where TOptions : class
    {
        if (configure is not null)
        {
            Services.Configure(configure);
        }

        Services.AddHttpClient<IReranker, TReranker>(client =>
        {
            client.Timeout = DefaultHttpTimeout;
        });

        return this;
    }

    /// <summary>
    /// Registers a reranker without additional options.
    /// </summary>
    public RagPipelineBuilder UseReranker<TReranker>()
        where TReranker : class, IReranker
    {
        Services.AddSingleton<IReranker, TReranker>();
        return this;
    }
}
