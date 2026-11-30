using Rentar.Modules.Rentals.Application.Queries;
using Rentar.Modules.Rentals.Contracts;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Rentals.Application;

public class RentalsModuleApi(
    ISender sender) : IRentalsModuleApi
{
    public Task<bool> IsCarAvailableAsync(int carId, DateTime rentDate, DateTime returnDate, CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new CheckCarAvailabilityQuery(carId, rentDate, returnDate), cancellationToken);
    }

    public Task<bool> HasRentalsAsync(int carId, CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new CheckCarHasRentalsQuery(carId), cancellationToken);
    }
}
