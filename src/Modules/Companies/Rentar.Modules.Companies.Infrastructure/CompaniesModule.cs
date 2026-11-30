using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rentar.Modules.Companies.Application;
using Rentar.Modules.Companies.Application.Common.Interfaces;
using Rentar.Modules.Companies.Application.Companies.Queries;
using Rentar.Modules.Companies.Contracts;
using Rentar.Modules.Companies.Infrastructure.Persistence;
using Rentar.Shared.Infrastructure.Messaging;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Infrastructure.Persistence;
using Rentar.Shared.Infrastructure.Persistence.Seeding;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Companies.Infrastructure;

/// <summary>
/// Companies registered on Rentar, their employees (Identity users) and the roles that say what each employee may do
/// in their company.
/// </summary>
public sealed class CompaniesModule : IModule
{
    public string Name => "Companies";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<CompaniesDbContext>(CompaniesDbContext.Schema, typeof(CompaniesModuleApi).Assembly);
        services.AddTransient<IDevelopmentDataSeeder, CompaniesDevelopmentDataSeeder>();
        services.AddModuleMessaging<CompaniesDbContext>(typeof(ICompaniesModuleApi).Assembly, typeof(CompaniesModuleApi).Assembly);
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);

        services.AddScoped<ICompanyRepository, CompanyRepository>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<ICompaniesModuleApi, CompaniesModuleApi>();

        services.AddUseCases(typeof(GetCompaniesByUserQuery).Assembly);
    }
}
