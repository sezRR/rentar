namespace Rentar.Shared.Application.Caching;

/// <summary>
/// A query whose answers are cached for <see cref="CacheDuration"/>, one per distinct query, under
/// <see cref="CacheTag"/>. A command that implements <see cref="IInvalidatesCache"/> for the same tag drops them all.
/// The query record implements it; the pipeline's <c>QueryCachingBehavior</c> applies it.
/// </summary>
/// <remarks>The query is part of the key as JSON, so a cached query must serialize to every value it asks with.</remarks>
public interface ICachedQuery
{
    static abstract string CacheTag { get; }

    static virtual TimeSpan CacheDuration { get; } = TimeSpan.FromMinutes(10);
}
