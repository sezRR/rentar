using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rentar.Modules.Rentals.Application;
using Rentar.Modules.Rentals.Application.Common.Interfaces;
using Rentar.Modules.Rentals.Domain;
using Rentar.Shared.Infrastructure.Persistence;
using Rentar.Shared.Kernel.Exceptions;

namespace Rentar.Modules.Rentals.Infrastructure.Persistence;

public class RentalRepository(RentalsDbContext context) : EfEntityRepositoryBase<Rental, RentalsDbContext>(context), IRentalRepository
{
    /// <remarks>
    /// Transaction-level advisory locks, taken car first, then customer, by every booking, so two bookings never wait
    /// on each other. Without them, two overlapping inserts can each wait for the other's exclusion check until
    /// PostgreSQL aborts one as a deadlock.
    /// </remarks>
    public async Task LockBookingsAsync(int carId, int customerId, CancellationToken cancellationToken = default)
    {
        await Context.Database.LockAsync(AdvisoryLocks.CarBookings, carId, cancellationToken);
        await Context.Database.LockAsync(AdvisoryLocks.CustomerBookings, customerId, cancellationToken);
    }

    public override async Task AddAsync(Rental entity, CancellationToken cancellationToken = default)
    {
        try
        {
            await base.AddAsync(entity, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ExclusionViolation,
            ConstraintName: "EX_Rentals_CarPeriod" or "EX_Rentals_CustomerPeriod"
        } conflict)
        {
            // A competing booking can commit after the application precheck. It is the same business conflict,
            // not an unexpected database error, and no rental-created event has been published for this insert.
            throw new ConflictException(conflict.ConstraintName == "EX_Rentals_CarPeriod"
                ? Messages.CarNotAvailable
                : Messages.CustomerNotAvailable);
        }
    }
}
