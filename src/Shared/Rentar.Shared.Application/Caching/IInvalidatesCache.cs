namespace Rentar.Shared.Application.Caching;

/// <summary>
/// A command that drops every answer cached under its <see cref="CacheTags"/> (see <see cref="ICachedQuery"/>) once its
/// handler has succeeded, and again after a transaction it joined has committed, so a read in between can not cache
/// what the command replaced. The command record implements it; the pipeline's <c>CacheInvalidationBehavior</c>
/// applies it.
/// </summary>
public interface IInvalidatesCache
{
    static abstract IReadOnlyList<string> CacheTags { get; }
}
