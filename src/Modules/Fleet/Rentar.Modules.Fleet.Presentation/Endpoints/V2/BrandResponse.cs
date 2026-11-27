using Rentar.Modules.Fleet.Domain;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V2;

/// <summary>A brand as v2 returns it.</summary>
public sealed record BrandResponse(int Id, string BrandName)
{
    internal static BrandResponse From(Brand brand)
    {
        return new BrandResponse(brand.Id, brand.BrandName);
    }
}
