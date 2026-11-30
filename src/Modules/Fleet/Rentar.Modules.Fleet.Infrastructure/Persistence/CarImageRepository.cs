using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Fleet.Infrastructure.Persistence;

public class CarImageRepository(FleetDbContext context) : EfEntityRepositoryBase<CarImage, FleetDbContext>(context), ICarImageRepository
{
}
