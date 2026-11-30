using Rentar.Shared.Kernel.Entities;

namespace Rentar.Modules.Payments.Domain;

/// <summary>
/// Card details of a payment. Never stored: the module's schema holds only its outbox and inbox.
/// </summary>
public class Payment : IEntity
{
    public required string CardNumber { get; init; }
    public required string HolderName { get; init; }
    public required string MounthOfExp { get; init; }
    public required string YearOfExp { get; init; }
    public required string CVC { get; init; }
    public int Amount { get; init; }
}
