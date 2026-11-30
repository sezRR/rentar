using Microsoft.Extensions.Caching.Hybrid;
using Rentar.Shared.Application.Caching;
using Rentar.Shared.Application.UseCases;
using System.Text.Json;

namespace Rentar.Shared.Application.Behaviors;

/// <summary>
/// Answers an <see cref="ICachedQuery"/> from <see cref="HybridCache"/>, and runs the rest of the pipeline only for a
/// query it has not answered yet. Concurrent misses for the same query run it once, with the cache's own cancellation
/// token, so one caller giving up does not cancel the others. Runs for queries that implement
/// <see cref="ICachedQuery"/>, inside validation.
/// </summary>
public sealed class QueryCachingBehavior<TQuery, TResult>(HybridCache cache) : IUseCaseBehavior<TQuery, TResult>
    where TQuery : ICachedQuery
{
    private static readonly HybridCacheEntryOptions Options = new()
    {
        Expiration = TQuery.CacheDuration,
        LocalCacheExpiration = TQuery.CacheDuration
    };

    private static readonly string[] Tags = [TQuery.CacheTag];

    public async Task<TResult> HandleAsync(TQuery query, UseCaseHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync(
            KeyOf(query),
            next,
            static (next, token) => new ValueTask<TResult>(next(token)),
            Options,
            Tags,
            cancellationToken);
    }

    /// <summary>
    /// The query's type and the values it asks with, e.g.
    /// <c>Rentar...GetCarsByBrandQuery:{"BrandId":1,"Page":null}</c>. The cancellation token is not part of it.
    /// </summary>
    private static string KeyOf(TQuery query)
    {
        return $"{typeof(TQuery).FullName}:{JsonSerializer.Serialize(query)}";
    }
}
