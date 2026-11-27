using System;

namespace Rentar.Shared.Application.Caching;

/// <summary>
/// Drops every answer cached under <paramref name="tag"/> (see <see cref="CachedAttribute"/>) once the command
/// handler has succeeded, and after its transaction has committed, so a read in between can not cache what the
/// command replaced. Put it on the handler's <c>HandleAsync</c>; a handler decorator applies it.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class InvalidatesCacheAttribute(string tag) : Attribute
{
    public string Tag { get; } = tag;
}
