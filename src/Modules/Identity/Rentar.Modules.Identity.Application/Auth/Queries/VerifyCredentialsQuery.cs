using Rentar.Modules.Identity.Application.Common.Interfaces;
using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Exceptions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Identity.Application.Auth.Queries;

/// <summary>
/// Answers the user the email and password belong to. Throws <see cref="InvalidCredentialsException"/> when no user
/// has that email or the password is wrong, and <see cref="ForbiddenException"/> when the user is inactive.
/// </summary>
/// <remarks>
/// A right password whose hash is weaker than a new one would be, e.g. a legacy one, is hashed again and stored, so
/// weak hashes go away as their users sign in. That is the one thing this query writes, and the caller never sees it.
/// </remarks>
public sealed record VerifyCredentialsQuery(string Email, string Password);

public sealed class VerifyCredentialsQueryHandler(IUserRepository userRepository, IPasswordHasher passwordHasher)
    : IQueryHandler<VerifyCredentialsQuery, User>
{
    /// <summary>Checked against when no user has the email; see <see cref="HandleAsync"/>.</summary>
    private readonly Lazy<StoredPassword> _decoy = new(() => passwordHasher.Hash(Guid.NewGuid().ToString()));

    public async Task<User> HandleAsync(VerifyCredentialsQuery query, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetAsync(u => u.Email == query.Email, cancellationToken);
        if (user is null)
        {
            // Hashing takes long on purpose; answering an unknown email without it would tell, by the time taken,
            // which emails are registered.
            passwordHasher.Verify(_decoy.Value, query.Password);
            throw new InvalidCredentialsException(Messages.UserNotFound);
        }

        var verification = passwordHasher.Verify(new StoredPassword(user.PasswordHash, user.PasswordSalt), query.Password);
        if (verification == PasswordVerification.Failed)
        {
            throw new InvalidCredentialsException(Messages.PasswordError);
        }

        // Inactive users too: their weak hash is as exposed as anyone's.
        if (verification == PasswordVerification.SucceededRehashNeeded)
        {
            var (hash, salt) = passwordHasher.Hash(query.Password);
            var rehashed = user.WithPasswordHash(hash, salt);
            await userRepository.ReplacePasswordHashAsync(rehashed, user.PasswordHash, cancellationToken);
            user = rehashed;
        }

        // Only said once the password is right, so it reveals nothing to someone guessing.
        if (!user.Status)
        {
            throw new ForbiddenException(Messages.UserNotActive);
        }

        return user;
    }
}
