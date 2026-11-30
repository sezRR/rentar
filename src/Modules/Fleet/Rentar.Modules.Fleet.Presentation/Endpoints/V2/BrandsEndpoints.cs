using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Fleet.Application.Brands.Commands;
using Rentar.Modules.Fleet.Application.Brands.Queries;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V2;

public class BrandsEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Brands", "brands", 2.0);

        group.MapGet("/", GetAll)
            .ProducesValidationProblem();
        group.MapGet("/{id:int}", GetById)
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/", Create)
            .ProducesValidationProblem();
        group.MapPut("/{id:int}", Update)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapDelete("/{id:int}", Delete)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<Ok<PagedResponse<BrandResponse>>> GetAll(
        ISender sender,
        [AsParameters] PageParameters paging,
        CancellationToken cancellationToken)
    {
        var brands = await sender.SendAsync(new GetBrandsQuery(paging.ToRequest()), cancellationToken);
        return RestResults.Paged(brands, BrandResponse.From);
    }

    private static async Task<Results<Ok<BrandResponse>, ProblemHttpResult>> GetById(
        ISender sender,
        int id,
        CancellationToken cancellationToken)
    {
        var brand = await sender.SendAsync(new GetBrandByIdQuery(id), cancellationToken);
        return brand is null ? RestResults.NotFound("Brand", id) : TypedResults.Ok(BrandResponse.From(brand));
    }

    private static async Task<Created<BrandResponse>> Create(
        ISender sender,
        HttpRequest request,
        BrandRequest body,
        CancellationToken cancellationToken)
    {
        var brand = await sender.SendAsync(new CreateBrandCommand(body.BrandName), cancellationToken);
        return RestResults.Created(request, brand.Id, BrandResponse.From(brand));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Update(
        ISender sender,
        int id,
        BrandRequest body,
        CancellationToken cancellationToken)
    {
        if (await sender.SendAsync(new GetBrandByIdQuery(id), cancellationToken) is null)
        {
            return RestResults.NotFound("Brand", id);
        }

        await sender.SendAsync(new UpdateBrandCommand(id, body.BrandName), cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Deletes the brand; a brand that cars still have answers 409.
    /// </summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(
        ISender sender,
        int id,
        CancellationToken cancellationToken)
    {
        if (await sender.SendAsync(new GetBrandByIdQuery(id), cancellationToken) is null)
        {
            return RestResults.NotFound("Brand", id);
        }

        await sender.SendAsync(new DeleteBrandCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }
}
