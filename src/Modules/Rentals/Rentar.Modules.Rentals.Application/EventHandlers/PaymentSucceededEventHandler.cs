using Rentar.Modules.Payments.Contracts.Events;
using Rentar.Modules.Rentals.Application.Commands;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Rentals.Application.EventHandlers;

public sealed class PaymentSucceededEventHandler(ISender sender)
    : IIntegrationEventHandler<PaymentSucceededEvent>
{
    public Task HandleAsync(PaymentSucceededEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new ConfirmRentalCommand(integrationEvent.RentalId), cancellationToken);
    }
}
