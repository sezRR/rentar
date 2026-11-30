using Rentar.Modules.Customers.Contracts.Events;
using Rentar.Modules.Findeks.Application.Commands;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Findeks.Application.EventHandlers;

/// <summary>Every customer starts with a Findeks rating, rather than having none until one is asked for.</summary>
public sealed class CustomerCreatedEventHandler(ISender sender)
    : IIntegrationEventHandler<CustomerCreatedEvent>
{
    public Task HandleAsync(CustomerCreatedEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new CalculateCustomerScoreCommand(integrationEvent.CustomerId), cancellationToken);
    }
}
