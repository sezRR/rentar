using Autofac.Features.Decorators;
using Microsoft.Extensions.Caching.Hybrid;
using Rentar.Shared.Application.Caching;
using Rentar.Shared.Application.UseCases;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Transactions;

namespace Rentar.Shared.Infrastructure.UseCases;

/// <summary>
/// Answers a query from <see cref="HybridCache"/> as its <see cref="CachedAttribute"/> asks, and runs the handler it
/// wraps only for a query it has not answered yet. Concurrent misses for the same query run the handler once.
/// </summary>
public sealed class CachingQueryHandler<TQuery, TResult> : IQueryHandler<TQuery, TResult>
{
    private readonly IQueryHandler<TQuery, TResult> _inner;
    private readonly HybridCache _cache;
    private readonly HybridCacheEntryOptions _options;
    private readonly string[] _tags;

    public CachingQueryHandler(IQueryHandler<TQuery, TResult> inner, HybridCache cache, IDecoratorContext context)
    {
        _inner = inner;
        _cache = cache;

        var cached = HandlerAttributes.Of<CachedAttribute>(context)[0];
        _options = new HybridCacheEntryOptions { Expiration = cached.Duration, LocalCacheExpiration = cached.Duration };
        _tags = [cached.Tag];
    }

    public async Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default)
    {
        return await _cache.GetOrCreateAsync(
            KeyOf(query),
            (Inner: _inner, Query: query),
            static (state, token) => new ValueTask<TResult>(state.Inner.HandleAsync(state.Query, token)),
            _options,
            _tags,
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

internal static class CacheInvalidation
{
    public static string[] TagsOf(IDecoratorContext context)
    {
        return HandlerAttributes.Of<InvalidatesCacheAttribute>(context).Select(attribute => attribute.Tag).Distinct().ToArray();
    }

    /// <summary>
    /// Drops the tags' entries now and, when the command ran inside a transaction it did not open itself, again once
    /// that commits: until then a read could still cache the values the command replaced. A command's own transaction
    /// has already committed here, since its decorator sits inside this one. Never cancelled: the change is made, and
    /// a request cancelled now must not leave its old values cached.
    /// </summary>
    public static async Task InvalidateAsync(HybridCache cache, string[] tags)
    {
        if (Transaction.Current is { } transaction)
        {
            transaction.TransactionCompleted += (_, completed) =>
            {
                if (completed.Transaction?.TransactionInformation.Status == TransactionStatus.Committed)
                {
                    // Raised while the committing scope is disposed, so it can not be awaited; the in-memory cache
                    // drops the entries at once.
                    _ = cache.RemoveByTagAsync(tags, CancellationToken.None).AsTask();
                }
            };
        }

        await cache.RemoveByTagAsync(tags, CancellationToken.None);
    }
}

/// <summary>Once the command handler it wraps has succeeded, drops the cache tags its <see cref="InvalidatesCacheAttribute"/>s name.</summary>
public sealed class CacheInvalidatingCommandHandler<TCommand>(ICommandHandler<TCommand> inner, HybridCache cache, IDecoratorContext context)
    : ICommandHandler<TCommand>
{
    private readonly string[] _tags = CacheInvalidation.TagsOf(context);

    public async Task HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        await inner.HandleAsync(command, cancellationToken);
        await CacheInvalidation.InvalidateAsync(cache, _tags);
    }
}

/// <summary>Once the command handler it wraps has succeeded, drops the cache tags its <see cref="InvalidatesCacheAttribute"/>s name.</summary>
public sealed class CacheInvalidatingCommandHandler<TCommand, TResult>(ICommandHandler<TCommand, TResult> inner, HybridCache cache, IDecoratorContext context)
    : ICommandHandler<TCommand, TResult>
{
    private readonly string[] _tags = CacheInvalidation.TagsOf(context);

    public async Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        var result = await inner.HandleAsync(command, cancellationToken);
        await CacheInvalidation.InvalidateAsync(cache, _tags);
        return result;
    }
}
