using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Application.Data;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Identity.Application.Common.Interfaces;

public interface IUserRepository : IEntityRepository<User>
{
    /// <summary>The operation claims granted to the user.</summary>
    Task<List<OperationClaim>> GetClaimsAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores <paramref name="rehashed"/>'s password hash and salt, and nothing else of it, unless the user's stored
    /// hash is no longer <paramref name="previousHash"/>: a password changed in the meantime is kept.
    /// </summary>
    Task ReplacePasswordHashAsync(User rehashed, byte[] previousHash, CancellationToken cancellationToken = default);
}
