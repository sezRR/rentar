namespace Rentar.Modules.Fleet.Application.Common.Models;

public sealed record CarDetailResponse
{
    public int Id { get; init; }

    /// <summary>The same value as <see cref="Id"/>: v1 clients read a car's id from both fields.</summary>
    public int CarId => Id;

    public int BrandId { get; init; }
    public string BrandName { get; init; }
    public int ColorId { get; init; }
    public string ColorName { get; init; }
    public int ModelYear { get; init; }
    public string Description { get; init; }
    public decimal DailyPrice { get; init; }
    public int MinimumFindeksRating { get; init; }
    public string ImagePath { get; init; }
}
