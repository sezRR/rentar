using Microsoft.Extensions.Caching.Memory;
using Rentar.Shared.Application.Caching;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Paging;
using System.Text.Json;
using ZiggyCreatures.Caching.Fusion;

namespace Rentar.Shared.Application.Behaviors;

/// <summary>
/// Answers an <see cref="ICachedQuery"/> from <see cref="IFusionCache"/>, and runs the rest of the pipeline only for a
/// query it has not answered yet. Concurrent misses for the same query on one host run it once; a caller that gives up
/// cancels only its own run, and a caller still waiting then runs the query itself. An empty answer is cached briefly,
/// or not at all after a cursor (see <see cref="HandleAsync"/>). Runs for queries that implement
/// <see cref="ICachedQuery"/>, inside validation.
/// </summary>
public sealed class QueryCachingBehavior<TQuery, TResult>(IFusionCache cache) : IUseCaseBehavior<TQuery, TResult>
    where TQuery : ICachedQuery
{
    private static readonly string[] Tags = [TQuery.CacheTag];

    /// <summary>How long an empty answer is cached: half a minute, or the query's own duration if that is shorter.</summary>
    private static readonly TimeSpan EmptyAnswerDuration =
        TQuery.CacheDuration < TimeSpan.FromSeconds(30) ? TQuery.CacheDuration : TimeSpan.FromSeconds(30);

    /// <remarks>
    /// An answer with items is cached for the query's <see cref="ICachedQuery.CacheDuration"/>. An empty one (see
    /// <see cref="IsEmpty"/>) is what an id a client made up is answered with, so a client can make up a new one with
    /// every request: it is cached for <see cref="EmptyAnswerDuration"/> only, which still spares the database a client
    /// asking for the same one again and again, and is the first answer the memory drops when it is full. After a
    /// cursor it is not cached at all: a client only gets a cursor for a page that has items after it, so an empty page
    /// after one is a cursor made up, or one whose items have just gone.
    /// </remarks>
    public async Task<TResult> HandleAsync(TQuery query, UseCaseHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        return await cache.GetOrSetAsync<TResult>(
            KeyOf(query),
            async (context, token) =>
            {
                var answer = await next(token);
                if (!IsEmpty(answer))
                {
                    return answer;
                }

                // Changes this call's copy of the options only.
                if (query is IPagedQuery { Page.After: not null })
                {
                    context.Options.SkipMemoryCacheWrite = true;
                    context.Options.SkipDistributedCacheWrite = true;
                    context.Options.SkipBackplaneNotifications = true;
                }
                else
                {
                    context.Options.Duration = EmptyAnswerDuration;
                    context.Options.Priority = CacheItemPriority.Low;
                }

                return answer;
            },
            // The cache's defaults (the Redis timeout, the entry's size against the memory limit) with the query's own.
            options: cache.CreateEntryOptions(static options =>
            {
                options.Duration = TQuery.CacheDuration;
                // Each caller gets its own copy of the answer, so one changing it (a page's list of items) cannot change
                // what the next caller is answered.
                options.EnableAutoClone = true;
            }),
            tags: Tags,
            token: cancellationToken);
    }

    /// <summary>No answer, or a page without items.</summary>
    private static bool IsEmpty(TResult answer)
    {
        return answer is null or IPage { Count: 0 };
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
