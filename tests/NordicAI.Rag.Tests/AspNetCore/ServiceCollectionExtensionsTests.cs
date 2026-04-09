using Microsoft.Extensions.DependencyInjection;
using NordicAI.Rag.AspNetCore;
using NordicAI.Rag.Core.Abstractions;
using NordicAI.Rag.Core.Pipeline;
using NordicAI.Rag.VectorStore;

namespace NordicAI.Rag.Tests.AspNetCore;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddRagPipeline_RegistersPipelineServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddRagPipeline(rag =>
        {
            rag.UseVectorStore<InMemoryVectorStore>();
            rag.UseEmbedder<Stubs.InMemoryEmbeddingProvider>();
            rag.UseChunker<TestChunker>();
        });

        // Register the stub provider manually since it has no DI constructor
        services.AddSingleton<IEmbeddingProvider>(new Stubs.InMemoryEmbeddingProvider());

        var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var ingestion = scope.ServiceProvider.GetService<IngestionPipeline>();
        var retrieval = scope.ServiceProvider.GetService<RetrievalPipeline>();

        Assert.NotNull(ingestion);
        Assert.NotNull(retrieval);
    }

    [Fact]
    public void AddRagPipeline_RegistersMetrics()
    {
        var services = new ServiceCollection();
        services.AddRagPipeline(_ => { });

        var provider = services.BuildServiceProvider();
        var metrics = provider.GetService<IRagMetrics>();

        Assert.NotNull(metrics);
    }

    /// <summary>
    /// Simple test chunker that doesn't need DI.
    /// </summary>
    private sealed class TestChunker : IDocumentChunker
    {
        public async IAsyncEnumerable<Core.Models.DocumentChunk> ChunkAsync(
            Core.Models.RawDocument document,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            yield return new Core.Models.DocumentChunk(
                $"{document.Id}:chunk:0", document.Id, document.Content, 0, document.Metadata);

            await Task.CompletedTask.ConfigureAwait(false);
        }
    }
}
