using Rentar.Modules.Identity.Application.Common.Interfaces;
using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Identity.Application.Auth.Commands;

/// <summary>Issues an access token carrying the user's operation claims.</summary>
public sealed record CreateAccessTokenCommand(User User) : ICommand<AccessToken>;

public sealed class CreateAccessTokenCommandHandler(IUserRepository userRepository, ITokenHelper tokenHelper) : ICommandHandler<CreateAccessTokenCommand, AccessToken>
{
    public async Task<AccessToken> HandleAsync(CreateAccessTokenCommand command, CancellationToken cancellationToken = default)
    {
        var claims = await userRepository.GetClaimsAsync(command.User, cancellationToken);
        return tokenHelper.CreateToken(command.User, claims);
    }
}
