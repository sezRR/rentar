using Rentar.Modules.Identity.Contracts.Events;
using Rentar.Modules.Rentals.Application.Commands;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Rentals.Application.EventHandlers;

/// <summary>A deactivated user will not come for their cars, so the rentals they have not started free them.</summary>
public sealed class UserDeactivatedEventHandler(ISender sender)
    : IIntegrationEventHandler<UserDeactivatedEvent>
{
    public Task HandleAsync(UserDeactivatedEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new CancelUpcomingRentalsOfUserCommand(integrationEvent.UserId), cancellationToken);
    }
}
