using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Fleet.Application;
using Rentar.Modules.Fleet.Application.Cars.Commands;
using Rentar.Modules.Fleet.Application.Cars.Queries;
using Rentar.Modules.Fleet.Application.Common.Models;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V1;

public class CarsEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Cars", "cars", 1.0);

        group.MapGet("/getall", GetAll);
        group.MapGet("/getcardetails", GetCarDetails);
        group.MapGet("/getcardetailsbyid", GetCarDetailsById);
        group.MapGet("/getcarsbybrandid", GetByBrandId);
        group.MapGet("/getcarsbycolorid", GetByColorId);
        group.MapGet("/getcarsbybrandidandcolorid", GetCarsByBrandIdAndColorId);
        group.MapPost("/add", Add);
        group.MapPost("/addreturnabledata", AddReturnableData);
        group.MapPost("/update", Update);
        group.MapPost("/delete", Delete);
    }

    private static async Task<Ok<V1Response<List<Car>>>> GetAll(ISender sender, CancellationToken cancellationToken)
    {
        return V1Results.Ok(await sender.SendAsync(new GetCarsQuery(), cancellationToken), Messages.CarsListed);
    }

    private static async Task<Ok<V1Response<List<CarDetailResponse>>>> GetCarDetails(
        ISender sender,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetCarDetailsQuery(), cancellationToken)).Items, null);
    }

    private static async Task<Ok<V1Response<CarDetailResponse?>>> GetCarDetailsById(
        ISender sender,
        int id,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok(await sender.SendAsync(new GetCarDetailsByIdQuery(id), cancellationToken), null);
    }

    private static async Task<Ok<V1Response<List<CarDetailResponse>>>> GetByBrandId(
        ISender sender,
        int brandId,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetCarsByBrandQuery(brandId), cancellationToken)).Items, null);
    }

    private static async Task<Ok<V1Response<List<CarDetailResponse>>>> GetByColorId(
        ISender sender,
        int colorId,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetCarsByColorQuery(colorId), cancellationToken)).Items, Messages.CarsListed);
    }

    private static async Task<Ok<V1Response<List<CarDetailResponse>>>> GetCarsByBrandIdAndColorId(
        ISender sender,
        int brandId,
        int colorId,
        CancellationToken cancellationToken)
    {
        var cars = (await sender.SendAsync(new GetCarsByBrandAndColorQuery(brandId, colorId), cancellationToken)).Items;
        return V1Results.Ok(cars, null);
    }

    private static async Task<Ok<V1Response>> Add(ISender sender, CreateCarCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.CarAdded);
    }

    /// <summary>
    /// Like <c>add</c>, but answers the stored car.
    /// </summary>
    private static async Task<Ok<V1Response<Car>>> AddReturnableData(
        ISender sender,
        CreateCarCommand command,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok(await sender.SendAsync(command, cancellationToken), null);
    }

    private static async Task<Ok<V1Response>> Update(ISender sender, UpdateCarCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.CarUpdated);
    }

    private static async Task<Ok<V1Response>> Delete(ISender sender, DeleteCarCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.CarDeleted);
    }
}
