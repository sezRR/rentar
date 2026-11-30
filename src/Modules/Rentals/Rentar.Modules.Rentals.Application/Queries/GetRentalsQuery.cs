using Rentar.Modules.Rentals.Application.Common.Interfaces;
using Rentar.Modules.Rentals.Domain;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Paging;

namespace Rentar.Modules.Rentals.Application.Queries;

/// <summary>Every rental, cancelled ones included, or one page of them.</summary>
public sealed record GetRentalsQuery(PageRequest? Page = null) : IPagedQuery<Rental>;

public sealed class GetRentalsQueryHandler(IRentalRepository rentalRepository) : IQueryHandler<GetRentalsQuery, Page<Rental>>
{
    public Task<Page<Rental>> HandleAsync(GetRentalsQuery query, CancellationToken cancellationToken = default)
    {
        return rentalRepository.GetPageAsync(query.Page, cancellationToken);
    }
}
