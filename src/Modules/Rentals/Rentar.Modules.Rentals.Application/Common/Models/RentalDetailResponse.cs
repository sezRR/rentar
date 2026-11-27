using System;

namespace Rentar.Modules.Rentals.Application.Common.Models;

public sealed record RentalDetailResponse
{
    public int RentalId { get; init; }
    public int CarId { get; init; }
    public string BrandName { get; init; }
    public string ColorName { get; init; }
    public int ModelYear { get; init; }
    public decimal DailyPrice { get; init; }
    public string UserName { get; init; }
    public string CompanyName { get; init; }
    public string Description { get; init; }
    public DateTime RentDate { get; init; }
    public DateTime ReturnDate { get; init; }
}
