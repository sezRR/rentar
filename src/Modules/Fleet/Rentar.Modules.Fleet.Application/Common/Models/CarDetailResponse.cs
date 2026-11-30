namespace Rentar.Modules.Fleet.Application.Common.Models;

public sealed record CarDetailResponse
{
    public int Id { get; init; }

    /// <summary>The same value as <see cref="Id"/>: v1 clients read a car's id from both fields.</summary>
    public int CarId => Id;

    public int BrandId { get; init; }
    public required string BrandName { get; init; }
    public int ColorId { get; init; }
    public required string ColorName { get; init; }
    public int ModelYear { get; init; }
    public required string Description { get; init; }
    public decimal DailyPrice { get; init; }
    public int MinimumFindeksRating { get; init; }
    /// <summary>The path of the car's first image, or <c>null</c> while it has none.</summary>
    public string? ImagePath { get; init; }
}
