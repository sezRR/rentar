using Rentar.Modules.Fleet.Domain;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V2;

/// <summary>A color as v2 returns it.</summary>
public sealed record ColorResponse(int Id, string ColorName)
{
    internal static ColorResponse From(Color color)
    {
        return new ColorResponse(color.Id, color.ColorName);
    }
}
