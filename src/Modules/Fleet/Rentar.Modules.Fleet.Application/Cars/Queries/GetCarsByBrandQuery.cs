using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Application.Common.Models;
using Rentar.Shared.Application.Caching;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Paging;

namespace Rentar.Modules.Fleet.Application.Cars.Queries;

/// <summary>The details of the brand's cars, or one page of them.</summary>
public sealed record GetCarsByBrandQuery(int BrandId, PageRequest? Page = null) : IPagedQuery, ICachedQuery
{
    public static string CacheTag => CarQueryCache.Tag;

    public static TimeSpan CacheDuration { get; } = TimeSpan.FromMinutes(10);
}

public sealed class GetCarsByBrandQueryHandler(ICarRepository carRepository) : IQueryHandler<GetCarsByBrandQuery, Page<CarDetailResponse>>
{
    public Task<Page<CarDetailResponse>> HandleAsync(GetCarsByBrandQuery query, CancellationToken cancellationToken = default)
    {
        return carRepository.GetCarDetailsPageAsync(c => c.BrandId == query.BrandId, query.Page, cancellationToken);
    }
}
