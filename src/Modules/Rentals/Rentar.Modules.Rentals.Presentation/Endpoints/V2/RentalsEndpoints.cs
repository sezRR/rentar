using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Rentals.Application.Commands;
using Rentar.Modules.Rentals.Application.Common.Models;
using Rentar.Modules.Rentals.Application.Queries;
using Rentar.Shared.Application.Security;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Rentals.Presentation.Endpoints.V2;

public class RentalsEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Rentals", "rentals", 2.0);

        group.MapGet("/", GetAll)
            .ProducesValidationProblem();
        group.MapGet("/{id:int}", GetById)
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/details", GetDetails)
            .ProducesValidationProblem();
        group.MapGet("/availability", GetAvailability);
        group.MapPost("/", Create)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // A company's rentals are addressed under it, and only its employees with the permission may see them.
        builder.MapVersionedGroup("Rentals", "companies/{companyId:int}/rentals", 2.0)
            .RequireAuthorization()
            .MapGet("/", GetByCompany)
            .ProducesValidationProblem()
            // Authentication refuses a missing or invalid token with an empty 401, not a problem.
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// One page of the rentals booked by the company's customers; needs <c>rentals.read</c> in the company. A company
    /// the caller does not work at answers 404.
    /// </summary>
    private static async Task<Ok<PagedResponse<RentalResponse>>> GetByCompany(
        ISender sender,
        ICurrentUser currentUser,
        int companyId,
        [AsParameters] PageParameters paging,
        CancellationToken cancellationToken)
    {
        var rentals = await sender.SendAsync(
            new GetCompanyRentalsQuery(currentUser.RequireUserId(), companyId, paging.ToRequest()),
            cancellationToken);
        return RestResults.Paged(rentals, RentalResponse.From);
    }

    /// <summary>
    /// Lists one page of rentals, optionally only those of a car, cancelled ones included; <c>status</c> tells them apart.
    /// </summary>
    private static async Task<Ok<PagedResponse<RentalResponse>>> GetAll(
        ISender sender,
        int? carId,
        [AsParameters] PageParameters paging,
        CancellationToken cancellationToken)
    {
        var rentals = carId is { } car
            ? await sender.SendAsync(new GetRentalsByCarQuery(car, paging.ToRequest()), cancellationToken)
            : await sender.SendAsync(new GetRentalsQuery(paging.ToRequest()), cancellationToken);

        return RestResults.Paged(rentals, RentalResponse.From);
    }

    private static async Task<Results<Ok<RentalResponse>, ProblemHttpResult>> GetById(
        ISender sender,
        int id,
        CancellationToken cancellationToken)
    {
        var rental = await sender.SendAsync(new GetRentalByIdQuery(id), cancellationToken);
        return rental is null ? RestResults.NotFound("Rental", id) : TypedResults.Ok(RentalResponse.From(rental));
    }

    /// <summary>
    /// One page of rentals together with their car, customer and user; a cancelled rental, and one whose car, customer
    /// or user is gone, is left out.
    /// </summary>
    private static async Task<Ok<PagedResponse<RentalDetailResponse>>> GetDetails(
        ISender sender,
        [AsParameters] PageParameters paging,
        CancellationToken cancellationToken)
    {
        return RestResults.Paged(await sender.SendAsync(new GetRentalDetailsQuery(paging.ToRequest()), cancellationToken));
    }

    private static async Task<Ok<RentalAvailabilityResponse>> GetAvailability(
        ISender sender,
        int carId,
        DateTime rentDate,
        DateTime returnDate,
        CancellationToken cancellationToken)
    {
        var available = await sender.SendAsync(new CheckCarAvailabilityQuery(carId, rentDate, returnDate), cancellationToken);
        return TypedResults.Ok(new RentalAvailabilityResponse(carId, rentDate, returnDate, available));
    }

    /// <summary>
    /// Books the rental; answers 201 with it <c>Pending</c>. Its payment is taken right after, and turns it
    /// <c>Confirmed</c>, or <c>Cancelled</c> when declined: a cancelled rental is kept, but holds no car or customer.
    /// An overlapping active booking of either the car or the customer answers 409.
    /// </summary>
    private static async Task<Created<RentalResponse>> Create(
        ISender sender,
        HttpRequest request,
        CreateRentalCommand command,
        CancellationToken cancellationToken)
    {
        var rental = await sender.SendAsync(command, cancellationToken);
        return RestResults.Created(request, rental.Id, RentalResponse.From(rental));
    }
}
