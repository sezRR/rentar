using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Fleet.Application.CarImages;
using Rentar.Modules.Fleet.Application.CarImages.Commands;
using Rentar.Modules.Fleet.Application.CarImages.Queries;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V2;

/// <summary>
/// Images belong to a car, so they are addressed under it: <c>/cars/{carId}/images</c>.
/// Only listing every image of every car has its own top-level collection, <c>/car-images</c>.
/// </summary>
public class CarImagesEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var images = builder.MapVersionedGroup("CarImages", "cars/{carId:int}/images", 2.0);

        images.MapGet("/", GetByCar)
            .ProducesValidationProblem();
        images.MapGet("/{imageId:int}", GetById)
            .ProducesProblem(StatusCodes.Status404NotFound);
        images.MapPost("/", Upload)
            .DisableAntiforgery()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        images.MapPut("/{imageId:int}", Replace)
            .DisableAntiforgery()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        images.MapDelete("/{imageId:int}", Delete)
            .ProducesProblem(StatusCodes.Status404NotFound);
        images.MapDelete("/", DeleteAll);

        builder.MapVersionedGroup("CarImages", "car-images", 2.0)
            .MapGet("/", GetAll)
            .ProducesValidationProblem();
    }

    private static async Task<Ok<PagedResponse<CarImageResponse>>> GetAll(
        ISender sender,
        [AsParameters] PageParameters paging,
        CancellationToken cancellationToken)
    {
        var images = await sender.SendAsync(new GetCarImagesQuery(paging.ToRequest()), cancellationToken);
        return RestResults.Paged(images, CarImageResponse.From);
    }

    private static async Task<Ok<PagedResponse<CarImageResponse>>> GetByCar(
        ISender sender,
        int carId,
        [AsParameters] PageParameters paging,
        CancellationToken cancellationToken)
    {
        var images = await sender.SendAsync(new GetCarImagesByCarQuery(carId, paging.ToRequest()), cancellationToken);
        return RestResults.Paged(images, CarImageResponse.From);
    }

    private static async Task<Results<Ok<CarImageResponse>, ProblemHttpResult>> GetById(
        ISender sender,
        int carId,
        int imageId,
        CancellationToken cancellationToken)
    {
        var carImage = await FindAsync(sender, carId, imageId, cancellationToken);
        return carImage is null ? RestResults.NotFound("Car image", imageId) : TypedResults.Ok(CarImageResponse.From(carImage));
    }

    /// <summary>
    /// Stores a PNG or JPEG sent as the <c>file</c> form field; without one the car gets the default image. A car that
    /// is not stored answers 404.
    /// </summary>
    private static async Task<Created<CarImageResponse>> Upload(
        ISender sender,
        HttpRequest request,
        int carId,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        var carImage = await sender.SendAsync(new AddCarImageCommand(carId, ToUpload(file)), cancellationToken);
        return RestResults.Created(request, carImage.Id, CarImageResponse.From(carImage));
    }

    /// <summary>
    /// Replaces the image's file with the PNG or JPEG sent as the <c>file</c> form field.
    /// </summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Replace(
        ISender sender,
        int carId,
        int imageId,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (await FindAsync(sender, carId, imageId, cancellationToken) is null)
        {
            return RestResults.NotFound("Car image", imageId);
        }

        // A missing file is turned down by the use case with the same message as an unsupported one.
        await sender.SendAsync(new ReplaceCarImageCommand(imageId, ToUpload(file)), cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(
        ISender sender,
        int carId,
        int imageId,
        CancellationToken cancellationToken)
    {
        if (await FindAsync(sender, carId, imageId, cancellationToken) is null)
        {
            return RestResults.NotFound("Car image", imageId);
        }

        await sender.SendAsync(new DeleteCarImageCommand(imageId), cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Deletes every image of the car. A car without images is already in that state, so this also answers 204.
    /// </summary>
    private static async Task<NoContent> DeleteAll(
        ISender sender,
        int carId,
        CancellationToken cancellationToken)
    {
        await sender.SendAsync(new DeleteCarImagesOfCarCommand(carId), cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// An image is only found under the car it belongs to.
    /// </summary>
    private static async Task<CarImage?> FindAsync(
        ISender sender,
        int carId,
        int imageId,
        CancellationToken cancellationToken)
    {
        var carImage = await sender.SendAsync(new GetCarImageByIdQuery(imageId), cancellationToken);
        return carImage?.CarId == carId ? carImage : null;
    }

    private static FileUpload? ToUpload(IFormFile? file)
    {
        return file is null ? null : new FileUpload(file.FileName, file.Length, file.OpenReadStream);
    }
}
