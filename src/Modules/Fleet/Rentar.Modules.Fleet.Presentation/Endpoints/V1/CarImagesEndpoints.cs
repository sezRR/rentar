using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Fleet.Application.CarImages;
using Rentar.Modules.Fleet.Application.CarImages.Commands;
using Rentar.Modules.Fleet.Application.CarImages.Queries;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;
using System.Globalization;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V1;

public class CarImagesEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("CarImages", "carimages", 1.0);

        group.MapGet("/getall", GetAll);
        group.MapGet("/getbyid", GetById);
        group.MapGet("/getbycarid", GetByCarId);
        group.MapPost("/add", Add).DisableAntiforgery();
        group.MapPost("/update", Update).DisableAntiforgery();
        group.MapDelete("/delete", Delete);
    }

    private static async Task<Ok<V1Response<List<CarImage>>>> GetAll(
        ISender sender,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetCarImagesQuery(), cancellationToken)).Items, null);
    }

    private static async Task<Ok<V1Response<CarImage?>>> GetById(
        ISender sender,
        int id,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok(await sender.SendAsync(new GetCarImageByIdQuery(id), cancellationToken), null);
    }

    private static async Task<Ok<V1Response<List<CarImage>>>> GetByCarId(
        ISender sender,
        int carId,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetCarImagesByCarQuery(carId), cancellationToken)).Items, null);
    }

    private static async Task<Ok<V1Response>> Add(
        ISender sender,
        // Optional, as v1 has always had them: a missing car id reads as 0, which no car has, and a missing file adds
        // the default image.
        [FromForm(Name = "carId")] string? carId,
        [FromForm(Name = "file")] IFormFile? file,
        CancellationToken cancellationToken)
    {
        await sender.SendAsync(new AddCarImageCommand(Convert.ToInt32(carId, CultureInfo.InvariantCulture), ToUpload(file)), cancellationToken);
        return V1Results.Ok(null);
    }

    private static async Task<Ok<V1Response>> Update(
        ISender sender,
        [FromForm(Name = "objectFile")] IFormFile? objectFile,
        [FromForm(Name = "carImage")] CarImageForm carImage,
        CancellationToken cancellationToken)
    {
        await sender.SendAsync(new ReplaceCarImageCommand(carImage.Id, ToUpload(objectFile)), cancellationToken);
        return V1Results.Ok(null);
    }

    /// <summary>
    /// Despite its name, <paramref name="id"/> is a car id: every image of that car is deleted.
    /// </summary>
    private static async Task<Results<Ok<V1Response>, BadRequest<string>>> Delete(
        ISender sender,
        int id,
        CancellationToken cancellationToken)
    {
        if ((await sender.SendAsync(new GetCarImagesByCarQuery(id), cancellationToken)).Items.Count == 0)
        {
            return TypedResults.BadRequest("This car do not have image!");
        }

        await sender.SendAsync(new DeleteCarImagesOfCarCommand(id), cancellationToken);
        return V1Results.Ok(null);
    }

    private static FileUpload? ToUpload(IFormFile? file)
    {
        return file == null ? null : new FileUpload(file.FileName, file.Length, file.OpenReadStream);
    }
}
