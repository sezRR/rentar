using Rentar.Modules.Payments.Application.Commands;
using Rentar.Modules.Rentals.Contracts.Events;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Payments.Application.EventHandlers;

/// <summary>A booked rental is paid for right away; Rentals hears the outcome back.</summary>
public sealed class RentalCreatedEventHandler(ISender sender)
    : IIntegrationEventHandler<RentalCreatedEvent>
{
    public Task HandleAsync(RentalCreatedEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new TakeRentalPaymentCommand(integrationEvent.RentalId), cancellationToken);
    }
}
