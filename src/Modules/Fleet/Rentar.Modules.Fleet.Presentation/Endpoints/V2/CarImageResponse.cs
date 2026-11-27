using Rentar.Modules.Fleet.Domain;
using System;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V2;

/// <summary>A car image as v2 returns it; <see cref="Date"/> is when its file was uploaded, in UTC.</summary>
public sealed record CarImageResponse(int Id, int CarId, string ImagePath, DateTimeOffset Date)
{
    internal static CarImageResponse From(CarImage image)
    {
        return new CarImageResponse(image.Id, image.CarId, image.ImagePath, image.Date);
    }
}
