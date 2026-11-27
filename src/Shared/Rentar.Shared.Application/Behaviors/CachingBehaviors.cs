using Microsoft.Extensions.Caching.Hybrid;
using Rentar.Shared.Application.Caching;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.UseCases;
using System.Text.Json;

namespace Rentar.Shared.Application.Behaviors;

/// <summary>
/// Answers an <see cref="ICachedQuery"/> from <see cref="HybridCache"/>, and runs the handler it wraps only for a query
/// it has not answered yet. Concurrent misses for the same query run the handler once. Wraps only queries that
/// implement <see cref="ICachedQuery"/>, inside validation.
/// </summary>
public sealed class QueryCachingBehavior<TQuery, TResult>(IQueryHandler<TQuery, TResult> inner, HybridCache cache)
    : IQueryHandler<TQuery, TResult>
    where TQuery : ICachedQuery
{
    private static readonly HybridCacheEntryOptions Options = new()
    {
        Expiration = TQuery.CacheDuration,
        LocalCacheExpiration = TQuery.CacheDuration
    };

    private static readonly string[] Tags = [TQuery.CacheTag];

    public async Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default)
    {
        return await cache.GetOrCreateAsync(
            KeyOf(query),
            (Inner: inner, Query: query),
            static (state, token) => new ValueTask<TResult>(state.Inner.HandleAsync(state.Query, token)),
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

internal static class CacheInvalidation
{
    /// <summary>
    /// Drops the tags' entries now and, when the command ran inside a transaction it did not open itself, e.g. the event
    /// dispatcher's, again once that commits: until then a read could still cache the values the command replaced. A
    /// command's own transaction has already committed here, since its behavior sits inside this one. Never cancelled:
    /// the change is made, and a request cancelled now must not leave its old values cached.
    /// </summary>
    public static async Task InvalidateAsync(HybridCache cache, string[] tags, IUnitOfWork unitOfWork)
    {
        if (unitOfWork.HasActiveTransaction)
        {
            unitOfWork.OnCommitted(() => cache.RemoveByTagAsync(tags, CancellationToken.None).AsTask());
        }

        await cache.RemoveByTagAsync(tags, CancellationToken.None);
    }
}

/// <summary>
/// Once the command handler it wraps has succeeded, drops the cache tags its <see cref="IInvalidatesCache"/> names.
/// Wraps only commands that implement <see cref="IInvalidatesCache"/>, between validation and the transaction.
/// </summary>
public sealed class CommandCacheInvalidationBehavior<TCommand>(
    ICommandHandler<TCommand> inner,
    HybridCache cache,
    IUnitOfWorkResolver unitOfWorks) : ICommandHandler<TCommand>
    where TCommand : IInvalidatesCache
{
    private static readonly string[] Tags = TCommand.CacheTags.Distinct().ToArray();

    public async Task HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        await inner.HandleAsync(command, cancellationToken);
        await CacheInvalidation.InvalidateAsync(cache, Tags, unitOfWorks.For(typeof(TCommand)));
    }
}

/// <summary>
/// Once the command handler it wraps has succeeded, drops the cache tags its <see cref="IInvalidatesCache"/> names.
/// Wraps only commands that implement <see cref="IInvalidatesCache"/>, between validation and the transaction.
/// </summary>
public sealed class CommandCacheInvalidationBehavior<TCommand, TResult>(
    ICommandHandler<TCommand, TResult> inner,
    HybridCache cache,
    IUnitOfWorkResolver unitOfWorks) : ICommandHandler<TCommand, TResult>
    where TCommand : IInvalidatesCache
{
    private static readonly string[] Tags = TCommand.CacheTags.Distinct().ToArray();

    public async Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        var result = await inner.HandleAsync(command, cancellationToken);
        await CacheInvalidation.InvalidateAsync(cache, Tags, unitOfWorks.For(typeof(TCommand)));
        return result;
    }
}
