using Rentar.Modules.Rentals.Application.Common.Interfaces;
using Rentar.Shared.Application.UseCases;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Rentals.Application.Queries;

/// <summary>Whether any rental, past, upcoming or cancelled, is of the Fleet car <see cref="CarId"/>.</summary>
public sealed record CheckCarHasRentalsQuery(int CarId);

public sealed class CheckCarHasRentalsQueryHandler(IRentalRepository rentalRepository) : IQueryHandler<CheckCarHasRentalsQuery, bool>
{
    public Task<bool> HandleAsync(CheckCarHasRentalsQuery query, CancellationToken cancellationToken = default)
    {
        return rentalRepository.AnyAsync(r => r.CarId == query.CarId, cancellationToken);
    }
}
