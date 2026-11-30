using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Identity.Application;
using Rentar.Modules.Identity.Application.Users.Commands;
using Rentar.Modules.Identity.Application.Users.Queries;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Identity.Presentation.Endpoints.V1;

public class UsersEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Users", "users", 1.0);

        group.MapGet("/getall", GetAll);
        group.MapGet("/getbymail", GetByMail);
        group.MapGet("/getuserbyid", GetUserById);
        group.MapPost("/add", Add);
        group.MapPost("/update", Update);
    }

    private static async Task<Ok<V1Response<List<UserResponse>>>> GetAll(ISender sender, CancellationToken cancellationToken)
    {
        var users = await sender.SendAsync(new GetUsersQuery(), cancellationToken);
        return V1Results.Ok(users.Items.ConvertAll(UserResponse.From), Messages.UsersListed);
    }

    private static async Task<Ok<V1Response<UserResponse?>>> GetByMail(
        ISender sender,
        string? email,
        CancellationToken cancellationToken)
    {
        // v1 has always answered a missing email with no user, rather than refusing the request.
        var user = await sender.SendAsync(new GetUserByEmailQuery(email ?? ""), cancellationToken);
        return V1Results.Ok(user is null ? null : UserResponse.From(user), null);
    }

    private static async Task<Ok<V1Response<UserResponse?>>> GetUserById(ISender sender, int id, CancellationToken cancellationToken)
    {
        var user = await sender.SendAsync(new GetUserByIdQuery(id), cancellationToken);
        return V1Results.Ok(user is null ? null : UserResponse.From(user), null);
    }

    private static async Task<Ok<V1Response>> Add(ISender sender, AddUserCommand command, CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.UserAdded);
    }

    private static async Task<Ok<V1Response<UserResponse>>> Update(
        ISender sender,
        UpdateUserCommand command,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok(UserResponse.From(await sender.SendAsync(command, cancellationToken)), Messages.UserUpdated);
    }
}
