using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rentar.Modules.Rentals.Application;
using Rentar.Modules.Rentals.Application.Common.Interfaces;
using Rentar.Modules.Rentals.Domain;
using Rentar.Shared.Infrastructure.Persistence;
using Rentar.Shared.Kernel.Exceptions;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Rentals.Infrastructure.Persistence;

public class RentalRepository(IDbContextFactory<RentalsDbContext> contextFactory) : EfEntityRepositoryBase<Rental, RentalsDbContext>(contextFactory), IRentalRepository
{
    // Advisory lock classes, so a car and a customer with the same id are locked independently.
    private const int CarBookings = 72630001;
    private const int CustomerBookings = 72630002;

    /// <remarks>
    /// Transaction-level advisory locks, taken car first, then customer, by every booking, so two bookings never wait
    /// on each other. Without them, two overlapping inserts can each wait for the other's exclusion check until
    /// PostgreSQL aborts one as a deadlock.
    /// </remarks>
    public async Task LockBookingsAsync(int carId, int customerId, CancellationToken cancellationToken = default)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CarBookings}, {carId})", cancellationToken);
        await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CustomerBookings}, {customerId})", cancellationToken);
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
