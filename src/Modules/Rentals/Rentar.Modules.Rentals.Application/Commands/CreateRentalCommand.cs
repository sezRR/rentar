using FluentValidation;
using Rentar.Modules.Rentals.Application.Common.Interfaces;
using Rentar.Modules.Rentals.Application.Common.Models;
using Rentar.Modules.Rentals.Application.Queries;
using Rentar.Modules.Rentals.Contracts.Events;
using Rentar.Modules.Rentals.Domain;
using Rentar.Shared.Application.Aspects.Transaction;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Application.Validation;
using Rentar.Shared.Kernel.Exceptions;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Transactions;

namespace Rentar.Modules.Rentals.Application.Commands;

/// <summary>
/// Books a rental and publishes <see cref="RentalCreatedEvent"/>, on which Payments takes its payment; answers the
/// stored rental, <see cref="RentalStatus.Pending"/> until the payment's outcome confirms or cancels it. Throws
/// <see cref="BusinessRuleException"/> when <see cref="GetRentalSnapshotQuery"/> does, as another module does not know
/// the car, the customer or its user, and <see cref="ConflictException"/> when an active rental overlaps the car's or
/// customer's period. The dates are local times, so they carry no UTC offset; touching endpoints count as overlap.
/// The rental keeps that snapshot of the car, the customer and the daily price, so later changes in those modules leave
/// it as it was booked.
/// </summary>
public sealed record CreateRentalCommand(int CarId, int CustomerId, DateTime RentDate, DateTime ReturnDate);

public sealed class CreateRentalCommandValidator : UseCaseValidator<CreateRentalCommand>
{
    public CreateRentalCommandValidator()
    {
        RuleFor(r => r.RentDate).NotEmpty();
        RuleFor(r => r.ReturnDate).ValidReturnDate(r => r.RentDate);
    }
}

public sealed class CreateRentalCommandHandler(
    IRentalRepository rentalRepository,
    IQueryHandler<GetRentalSnapshotQuery, RentalSnapshotResponse> getSnapshot,
    IEventPublisher eventPublisher) : ICommandHandler<CreateRentalCommand, Rental>
{
    // Bookings of the same car or customer take turns (LockBookingsAsync), and read committed lets each one's check see
    // the bookings committed before its turn. The exclusion constraints still refuse an overlap that gets past the
    // check. The rental and its outbox event commit together.
    [TransactionScopeAspect(IsolationLevel.ReadCommitted)]
    public async Task<Rental> HandleAsync(CreateRentalCommand command, CancellationToken cancellationToken = default)
    {
        var snapshot = await getSnapshot.HandleAsync(new GetRentalSnapshotQuery(command.CarId, command.CustomerId), cancellationToken);

        await rentalRepository.LockBookingsAsync(command.CarId, command.CustomerId, cancellationToken);

        if (await rentalRepository.AnyAsync(
            r => r.CarId == command.CarId
                && r.Status != RentalStatus.Cancelled
                && r.ReturnDate >= command.RentDate
                && r.RentDate <= command.ReturnDate,
            cancellationToken))
        {
            throw new ConflictException(Messages.CarNotAvailable);
        }

        // Customers enforces one account per user, so reserving the customer also reserves that user's period.
        if (await rentalRepository.AnyAsync(
            r => r.CustomerId == command.CustomerId
                && r.Status != RentalStatus.Cancelled
                && r.ReturnDate >= command.RentDate
                && r.RentDate <= command.ReturnDate,
            cancellationToken))
        {
            throw new ConflictException(Messages.CustomerNotAvailable);
        }

        var rental = new Rental(
            command.CarId,
            command.CustomerId,
            command.RentDate,
            command.ReturnDate,
            snapshot.Car,
            snapshot.Customer,
            snapshot.DailyPrice);

        await rentalRepository.AddAsync(rental, cancellationToken);

        await eventPublisher.PublishAsync(
            new RentalCreatedEvent(rental.Id, rental.CarId, rental.CustomerId, rental.RentDate, rental.ReturnDate),
            cancellationToken);

        return rental;
    }
}
