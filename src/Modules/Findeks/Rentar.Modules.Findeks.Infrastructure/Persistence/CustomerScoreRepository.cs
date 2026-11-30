using Rentar.Modules.Findeks.Application.Common.Interfaces;
using Rentar.Modules.Findeks.Domain;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Findeks.Infrastructure.Persistence;

public class CustomerScoreRepository(FindeksDbContext context)
    : EfEntityRepositoryBase<CustomerScore, FindeksDbContext>(context), ICustomerScoreRepository
{
}
