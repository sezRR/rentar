using Microsoft.EntityFrameworkCore;
using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Fleet.Infrastructure.Persistence;

public class BrandRepository(IDbContextFactory<FleetDbContext> contextFactory) : EfEntityRepositoryBase<Brand, FleetDbContext>(contextFactory), IBrandRepository
{
}
