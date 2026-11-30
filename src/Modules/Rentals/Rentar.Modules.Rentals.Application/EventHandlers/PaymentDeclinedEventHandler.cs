using Rentar.Modules.Payments.Contracts.Events;
using Rentar.Modules.Rentals.Application.Commands;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Rentals.Application.EventHandlers;

public sealed class PaymentDeclinedEventHandler(ISender sender)
    : IIntegrationEventHandler<PaymentDeclinedEvent>
{
    public Task HandleAsync(PaymentDeclinedEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new CancelRentalCommand(integrationEvent.RentalId), cancellationToken);
    }
}
