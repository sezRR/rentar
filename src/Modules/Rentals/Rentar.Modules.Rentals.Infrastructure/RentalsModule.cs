using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rentar.Modules.Rentals.Application;
using Rentar.Modules.Rentals.Application.Common.Interfaces;
using Rentar.Modules.Rentals.Application.Queries;
using Rentar.Modules.Rentals.Contracts;
using Rentar.Modules.Rentals.Infrastructure.Persistence;
using Rentar.Shared.Infrastructure.Messaging;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Infrastructure.Persistence;
using Rentar.Shared.Infrastructure.Persistence.Seeding;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Rentals.Infrastructure;

/// <summary>
/// Rentals of Fleet cars by customers. Reads the other modules only through their contracts.
/// </summary>
public sealed class RentalsModule : IModule
{
    public string Name => "Rentals";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<RentalsDbContext>(RentalsDbContext.Schema, typeof(RentalsModuleApi).Assembly);
        services.AddTransient<IDevelopmentDataSeeder, RentalsDevelopmentDataSeeder>();
        services.AddModuleMessaging<RentalsDbContext>(typeof(IRentalsModuleApi).Assembly, typeof(RentalsModuleApi).Assembly);
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);

        services.AddScoped<IRentalRepository, RentalRepository>();
        services.AddScoped<IRentalsModuleApi, RentalsModuleApi>();

        services.AddUseCases(typeof(GetRentalsQuery).Assembly);
    }
}
