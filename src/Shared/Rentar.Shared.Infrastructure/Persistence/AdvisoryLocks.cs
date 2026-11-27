using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Transactions;

namespace Rentar.Shared.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL transaction-level advisory locks: use cases that check something and then change it take one first, so
/// two of them touching the same thing run one after the other, and the second one's check sees what the first
/// committed. Read committed would otherwise let both pass their check. Each kind of thing locked has a class of its
/// own, listed here so no two collide.
/// </summary>
public static class AdvisoryLocks
{
    /// <summary>Bookings of a car, by car id.</summary>
    public const int CarBookings = 72630001;

    /// <summary>Bookings of a customer, by customer id.</summary>
    public const int CustomerBookings = 72630002;

    /// <summary>Images added to a car, by car id: a car has at most five.</summary>
    public const int CarImages = 72630003;

    /// <summary>Employees removed from a company, by company id: a company keeps one who holds every permission.</summary>
    public const int CompanyEmployees = 72630004;

    extension(DatabaseFacade database)
    {
        /// <summary>
        /// Waits for the lock on <paramref name="key"/> in <paramref name="lockClass"/>, and holds it until the ambient
        /// transaction ends. Throws outside a transaction, where the lock would be released at once.
        /// </summary>
        public async Task LockAsync(int lockClass, int key, CancellationToken cancellationToken = default)
        {
            if (Transaction.Current is null)
            {
                throw new InvalidOperationException("An advisory lock only holds inside a transaction; give the use case's handler [Transactional].");
            }

            await database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({lockClass}, {key})", cancellationToken);
        }
    }
}
