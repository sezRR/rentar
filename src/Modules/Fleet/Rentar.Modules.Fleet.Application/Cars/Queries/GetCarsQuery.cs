using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Fleet.Application.Cars.Queries;

public sealed record GetCarsQuery : IQuery<List<Car>>;

public sealed class GetCarsQueryHandler(ICarRepository carRepository) : IQueryHandler<GetCarsQuery, List<Car>>
{
    public Task<List<Car>> HandleAsync(GetCarsQuery query, CancellationToken cancellationToken = default)
    {
        return carRepository.GetAllAsync(cancellationToken);
    }
}
