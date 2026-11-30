using Rentar.Modules.Rentals.Domain;
using Rentar.Shared.Application.Data;

namespace Rentar.Modules.Rentals.Application.Common.Interfaces;

public interface IRentalRepository : IEntityRepository<Rental>
{
    /// <summary>
    /// Waits until no other transaction is booking the car or the customer, and keeps both reserved for this booking
    /// until the use case's transaction ends.
    /// </summary>
    Task LockBookingsAsync(int carId, int customerId, CancellationToken cancellationToken = default);
}
