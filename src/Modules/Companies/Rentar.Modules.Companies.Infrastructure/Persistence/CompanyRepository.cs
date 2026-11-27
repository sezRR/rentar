using Rentar.Modules.Companies.Application.Common.Interfaces;
using Rentar.Modules.Companies.Domain;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Companies.Infrastructure.Persistence;

public class CompanyRepository(CompaniesDbContext context)
    : EfEntityRepositoryBase<Company, CompaniesDbContext>(context), ICompanyRepository
{
    public async Task RegisterAsync(Company company, CancellationToken cancellationToken = default)
    {
        // Unlike AddAsync, Add follows the navigations, so the roles, employees and role grants go in the same save.
        Context.Companies.Add(company);
        await SaveChangesAsync(cancellationToken);
    }
}
