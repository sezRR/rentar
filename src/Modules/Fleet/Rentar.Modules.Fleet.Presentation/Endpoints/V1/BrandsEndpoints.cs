using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Fleet.Application;
using Rentar.Modules.Fleet.Application.Brands.Commands;
using Rentar.Modules.Fleet.Application.Brands.Queries;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V1;

public class BrandsEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Brands", "brands", 1.0);

        group.MapGet("/getall", GetAll);
        group.MapGet("/getbyid", GetById);
        group.MapPost("/add", Add);
        group.MapPost("/update", Update);
        group.MapPost("/delete", Delete);
    }

    private static async Task<Ok<V1Response<List<Brand>>>> GetAll(ISender sender, CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetBrandsQuery(), cancellationToken)).Items, Messages.BrandsListed);
    }

    private static async Task<Ok<V1Response<Brand?>>> GetById(ISender sender, int id, CancellationToken cancellationToken)
    {
        return V1Results.Ok(await sender.SendAsync(new GetBrandByIdQuery(id), cancellationToken), null);
    }

    private static async Task<Ok<V1Response>> Add(ISender sender, CreateBrandCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.BrandAdded);
    }

    private static async Task<Ok<V1Response>> Update(ISender sender, UpdateBrandCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.BrandUpdated);
    }

    private static async Task<Ok<V1Response>> Delete(ISender sender, DeleteBrandCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.BrandDeleted);
    }
}
