using Asistente.Api.Contracts;
using Asistente.Api.UseCases;

namespace Asistente.Api.Search;

/// <summary>Search and ingestion (task T5): BM25 retriever, inverted index, ingest use case and its background queue.</summary>
public static class SearchModule
{
    public static IServiceCollection AddSearch(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = configuration.GetSection("Search").Get<SearchOptions>() ?? new SearchOptions();
        if (options.TopK < 1 || options.K1 <= 0 || options.B is < 0 or > 1 || options.MinScore < 0)
        {
            throw new InvalidOperationException("Search settings out of range: TopK ≥ 1, K1 > 0, 0 ≤ B ≤ 1, MinScore ≥ 0.");
        }

        services.AddSingleton(options);
        services.AddSingleton<IndexWriteLock>();
        services.AddSingleton<IngestChannel>();
        services.AddHostedService<IngestWorker>();
        services.AddScoped<InvertedIndex>();
        services.AddScoped<IngestDocument>();
        services.AddScoped<IRetriever, Bm25Retriever>();
        return services;
    }
}
