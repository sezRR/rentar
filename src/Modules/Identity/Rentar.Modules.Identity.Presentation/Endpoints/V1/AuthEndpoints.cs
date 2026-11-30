using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Identity.Application;
using Rentar.Modules.Identity.Application.Auth;
using Rentar.Modules.Identity.Application.Auth.Commands;
using Rentar.Modules.Identity.Application.Auth.Queries;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Exceptions;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Identity.Presentation.Endpoints.V1;

public class AuthEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Auth", "auth", 1.0);

        group.MapPost("/login", Login);
        group.MapPost("/checkpassword", CheckPassword);
        group.MapPost("/register", Register);
    }

    /// <summary>
    /// Bad credentials answer the reason as a bare string, not the usual v1 body; v1 clients rely on that.
    /// </summary>
    private static async Task<Results<Ok<V1Response<AccessToken>>, BadRequest<string>>> Login(
        ISender sender,
        VerifyCredentialsQuery credentials,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await sender.SendAsync(credentials, cancellationToken);
            var token = await sender.SendAsync(new CreateAccessTokenCommand(user), cancellationToken);
            return V1Results.Ok(token, Messages.AccessTokenCreated);
        }
        catch (InvalidCredentialsException e)
        {
            return TypedResults.BadRequest(e.Message);
        }
    }

    private static async Task<Results<Ok<V1Response<UserResponse>>, BadRequest<string>>> CheckPassword(
        ISender sender,
        VerifyCredentialsQuery credentials,
        CancellationToken cancellationToken)
    {
        try
        {
            return V1Results.Ok(UserResponse.From(await sender.SendAsync(credentials, cancellationToken)), Messages.SuccessfulLogin);
        }
        catch (InvalidCredentialsException e)
        {
            return TypedResults.BadRequest(e.Message);
        }
    }

    private static async Task<Ok<V1Response<AccessToken>>> Register(
        ISender sender,
        RegisterUserCommand registration,
        CancellationToken cancellationToken)
    {
        var user = await sender.SendAsync(registration, cancellationToken);
        var token = await sender.SendAsync(new CreateAccessTokenCommand(user), cancellationToken);
        return V1Results.Ok(token, Messages.AccessTokenCreated);
    }
}
