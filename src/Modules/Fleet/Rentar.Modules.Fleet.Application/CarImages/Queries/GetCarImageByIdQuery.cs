using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Fleet.Application.CarImages.Queries;

/// <summary>Answers the image, or <c>null</c> when there is none with that id.</summary>
public sealed record GetCarImageByIdQuery(int Id) : IQuery<CarImage?>;

public sealed class GetCarImageByIdQueryHandler(ICarImageRepository carImageRepository) : IQueryHandler<GetCarImageByIdQuery, CarImage?>
{
    public Task<CarImage?> HandleAsync(GetCarImageByIdQuery query, CancellationToken cancellationToken = default)
    {
        return carImageRepository.GetAsync(c => c.Id == query.Id, cancellationToken);
    }
}
