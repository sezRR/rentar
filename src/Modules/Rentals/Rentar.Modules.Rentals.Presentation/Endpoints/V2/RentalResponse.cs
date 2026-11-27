using Rentar.Modules.Rentals.Domain;
using System;

namespace Rentar.Modules.Rentals.Presentation.Endpoints.V2;

/// <summary>
/// A rental as v2 returns it: its local wall-clock period, its status, and the car, customer and prices it was booked
/// with.
/// </summary>
public sealed record RentalResponse(
    int Id,
    int CarId,
    int CustomerId,
    DateTime RentDate,
    DateTime ReturnDate,
    RentalStatus Status,
    RentalCarResponse Car,
    RentalCustomerResponse Customer,
    decimal DailyPrice,
    decimal TotalPrice)
{
    internal static RentalResponse From(Rental rental)
    {
        return new RentalResponse(
            rental.Id,
            rental.CarId,
            rental.CustomerId,
            rental.RentDate,
            rental.ReturnDate,
            rental.Status,
            RentalCarResponse.From(rental.Car),
            RentalCustomerResponse.From(rental.Customer),
            rental.DailyPrice,
            rental.TotalPrice);
    }
}

/// <summary>The car as it was when the rental was booked.</summary>
public sealed record RentalCarResponse(int BrandId, string BrandName, int ColorId, string ColorName, int ModelYear, string Description)
{
    internal static RentalCarResponse From(RentalCarSnapshot car)
    {
        return new RentalCarResponse(car.BrandId, car.BrandName, car.ColorId, car.ColorName, car.ModelYear, car.Description);
    }
}

/// <summary>
/// The customer's user and company as they were when the rental was booked; the company fields are <c>null</c> for a
/// customer with no company.
/// </summary>
public sealed record RentalCustomerResponse(string FirstName, string LastName, int? CompanyId, string CompanyName)
{
    internal static RentalCustomerResponse From(RentalCustomerSnapshot customer)
    {
        return new RentalCustomerResponse(customer.FirstName, customer.LastName, customer.CompanyId, customer.CompanyName);
    }
}
