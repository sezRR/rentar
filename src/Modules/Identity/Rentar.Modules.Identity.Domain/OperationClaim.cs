using Rentar.Shared.Kernel.Entities;

namespace Rentar.Modules.Identity.Domain;

public class OperationClaim : IEntity
{
    public int Id { get; init; }

    /// <summary>Unique; carried in access tokens as a role.</summary>
    public required string Name { get; init; }

    /// <summary>The users the claim is granted to, linked through <see cref="UserOperationClaim"/>.</summary>
    public ICollection<User> Users { get; init; } = [];
}
