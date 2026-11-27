using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rentar.Modules.Fleet.Application;
using Rentar.Modules.Fleet.Application.Brands.Queries;
using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Contracts;
using Rentar.Modules.Fleet.Infrastructure.Persistence;
using Rentar.Modules.Fleet.Infrastructure.Storage;
using Rentar.Shared.Infrastructure.Messaging;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Infrastructure.Persistence;
using Rentar.Shared.Infrastructure.Persistence.Seeding;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Fleet.Infrastructure;

/// <summary>
/// The cars on offer: brands, colors, cars and their images.
/// </summary>
public sealed class FleetModule : IModule
{
    public string Name => "Fleet";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<FleetDbContext>(FleetDbContext.Schema, typeof(FleetModuleApi).Assembly);
        services.AddTransient<IDevelopmentDataSeeder, FleetDevelopmentDataSeeder>();
        services.AddModuleMessaging<FleetDbContext>(typeof(IFleetModuleApi).Assembly, typeof(FleetModuleApi).Assembly);
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);

        services.AddOptions<ImageStorageOptions>().BindConfiguration(ImageStorageOptions.SectionName);

        services.AddScoped<IBrandRepository, BrandRepository>();
        services.AddScoped<IColorRepository, ColorRepository>();
        services.AddScoped<ICarRepository, CarRepository>();
        services.AddScoped<ICarImageRepository, CarImageRepository>();
        services.AddScoped<IImageStorage, LocalImageStorage>();
        services.AddScoped<IFleetModuleApi, FleetModuleApi>();

        services.AddUseCases(typeof(GetBrandsQuery).Assembly);
    }
}
