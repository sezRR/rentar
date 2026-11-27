namespace Rentar.Modules.Rentals.Application.Common.Models;

public sealed record RentalDetailResponse
{
    public int RentalId { get; init; }
    public int CarId { get; init; }
    public required string BrandName { get; init; }
    public required string ColorName { get; init; }
    public int ModelYear { get; init; }
    public decimal DailyPrice { get; init; }
    public required string UserName { get; init; }
    /// <summary>The name of the company the customer rented for, or <c>null</c> for one renting for themselves.</summary>
    public string? CompanyName { get; init; }
    public required string Description { get; init; }
    public DateTime RentDate { get; init; }
    public DateTime ReturnDate { get; init; }
}
