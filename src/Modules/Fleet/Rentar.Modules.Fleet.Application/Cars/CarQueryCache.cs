namespace Rentar.Modules.Fleet.Application.Cars;

/// <summary>
/// The car queries' cached answers, e.g. <see cref="Queries.GetCarsByBrandQueryHandler"/>'s, which show each car's
/// brand and color names and first image. Every use case that changes one of those drops them.
/// </summary>
internal static class CarQueryCache
{
    public const string Tag = "fleet.car-details";
}
