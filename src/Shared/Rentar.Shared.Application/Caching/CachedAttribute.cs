using System;

namespace Rentar.Shared.Application.Caching;

/// <summary>
/// Caches a query handler's answers for <paramref name="minutes"/>, one per distinct query, under
/// <paramref name="tag"/>. A command handler with <see cref="InvalidatesCacheAttribute"/> for the same tag drops them
/// all. Put it on the handler's <c>HandleAsync</c>; a handler decorator applies it.
/// </summary>
/// <remarks>The query is part of the key as JSON, so a cached query must serialize to every value it asks with.</remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CachedAttribute(string tag, int minutes) : Attribute
{
    public string Tag { get; } = tag;

    public TimeSpan Duration { get; } = TimeSpan.FromMinutes(minutes);
}
