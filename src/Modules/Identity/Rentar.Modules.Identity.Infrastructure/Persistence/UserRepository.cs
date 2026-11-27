using Microsoft.EntityFrameworkCore;
using Rentar.Modules.Identity.Application;
using Rentar.Modules.Identity.Application.Common.Interfaces;
using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Identity.Infrastructure.Persistence;

public class UserRepository(IDbContextFactory<IdentityDbContext> contextFactory) : EfEntityRepositoryBase<User, IdentityDbContext>(contextFactory), IUserRepository
{
    protected override string? ConflictMessageFor(string index)
    {
        return index == "IX_Users_Email" ? Messages.UserAlreadyExists : null;
    }

    public async Task<List<OperationClaim>> GetClaimsAsync(User user, CancellationToken cancellationToken = default)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);

        // The skip navigation reads through the UserOperationClaims join table.
        return await context.Users
            .Where(u => u.Id == user.Id)
            .SelectMany(u => u.OperationClaims)
            .ToListAsync(cancellationToken);
    }

    public async Task ReplacePasswordHashAsync(User rehashed, byte[] previousHash, CancellationToken cancellationToken = default)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);

        // Only the password columns: a whole-entity update could write back details changed since the user was read.
        await context.Users
            .Where(u => u.Id == rehashed.Id && u.PasswordHash == previousHash)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(u => u.PasswordHash, rehashed.PasswordHash)
                    .SetProperty(u => u.PasswordSalt, rehashed.PasswordSalt),
                cancellationToken);
    }
}
