using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Fleet.Application;
using Rentar.Modules.Fleet.Application.Colors.Commands;
using Rentar.Modules.Fleet.Application.Colors.Queries;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Fleet.Presentation.Endpoints.V1;

public class ColorsEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Colors", "colors", 1.0);

        group.MapGet("/getall", GetAll);
        group.MapGet("/getbyid", GetById);
        group.MapPost("/add", Add);
        group.MapPost("/update", Update);
        group.MapPost("/delete", Delete);
    }

    private static async Task<Ok<V1Response<List<Color>>>> GetAll(ISender sender, CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetColorsQuery(), cancellationToken)).Items, Messages.ColorsListed);
    }

    private static async Task<Ok<V1Response<Color?>>> GetById(ISender sender, int id, CancellationToken cancellationToken)
    {
        return V1Results.Ok(await sender.SendAsync(new GetColorByIdQuery(id), cancellationToken), null);
    }

    private static async Task<Ok<V1Response>> Add(ISender sender, CreateColorCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.ColorAdded);
    }

    private static async Task<Ok<V1Response>> Update(ISender sender, UpdateColorCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.ColorUpdated);
    }

    private static async Task<Ok<V1Response>> Delete(ISender sender, DeleteColorCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.ColorDeleted);
    }
}
