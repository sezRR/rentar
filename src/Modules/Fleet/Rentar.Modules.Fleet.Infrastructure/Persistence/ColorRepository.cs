using Microsoft.EntityFrameworkCore;
using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Fleet.Infrastructure.Persistence;

public class ColorRepository(IDbContextFactory<FleetDbContext> contextFactory) : EfEntityRepositoryBase<Color, FleetDbContext>(contextFactory), IColorRepository
{
}
