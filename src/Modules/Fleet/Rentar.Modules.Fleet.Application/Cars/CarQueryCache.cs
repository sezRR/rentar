namespace Rentar.Modules.Fleet.Application.Cars;

/// <summary>
/// The car queries' cached answers, e.g. <see cref="Queries.GetCarsByBrandQueryHandler"/>'s, which show each car's
/// brand and color names and first image. Every use case that changes one of those clears them.
/// </summary>
internal static class CarQueryCache
{
    /// <summary>Matches the cache key of every car query.</summary>
    public const string Pattern = @"Rentar\.Modules\.Fleet\.Application\.Cars\.Queries\.";

    /// <summary>
    /// Ahead of <c>TransactionScopeAspect</c>, so the cache is cleared once the change has committed; cleared before,
    /// a read in between could cache what the change is replacing.
    /// </summary>
    public const int Priority = -1;
}
