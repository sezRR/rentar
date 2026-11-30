using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Identity.Application.Auth;
using Rentar.Modules.Identity.Application.Auth.Commands;
using Rentar.Modules.Identity.Application.Auth.Queries;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Identity.Presentation.Endpoints.V2;

/// <summary>
/// Logging in creates an access token. Accounts are created through <c>POST /users</c>.
/// </summary>
public class AuthEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Auth", "auth", 2.0);

        group.MapPost("/tokens", CreateToken)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }

    /// <summary>
    /// Bad credentials answer 401 with the same detail whatever was wrong, so the response does not reveal which
    /// accounts exist. The right credentials of an inactive user answer 403.
    /// </summary>
    private static async Task<Ok<AccessToken>> CreateToken(
        ISender sender,
        VerifyCredentialsQuery credentials,
        CancellationToken cancellationToken)
    {
        var user = await sender.SendAsync(credentials, cancellationToken);
        return TypedResults.Ok(await sender.SendAsync(new CreateAccessTokenCommand(user), cancellationToken));
    }
}
