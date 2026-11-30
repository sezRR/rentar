using Rentar.Modules.Identity.Application.Common.Interfaces;
using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Identity.Application.Users.Queries;

/// <summary>Answers the user, or <c>null</c> when no user has that email.</summary>
public sealed record GetUserByEmailQuery(string Email) : IQuery<User?>;

public sealed class GetUserByEmailQueryHandler(IUserRepository userRepository) : IQueryHandler<GetUserByEmailQuery, User?>
{
    public Task<User?> HandleAsync(GetUserByEmailQuery query, CancellationToken cancellationToken = default)
    {
        return userRepository.GetAsync(u => u.Email == query.Email, cancellationToken);
    }
}
