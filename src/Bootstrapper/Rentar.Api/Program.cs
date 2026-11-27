using Asp.Versioning;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rentar.Api.Observability;
using Rentar.Api.OpenApi;
using Rentar.Modules.Companies.Infrastructure;
using Rentar.Modules.Customers.Infrastructure;
using Rentar.Modules.Findeks.Infrastructure;
using Rentar.Modules.Fleet.Infrastructure;
using Rentar.Modules.Identity.Infrastructure;
using Rentar.Modules.Payments.Infrastructure;
using Rentar.Modules.Rentals.Infrastructure;
using Rentar.Shared.Application.IoC;
using Rentar.Shared.Infrastructure;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Infrastructure.Persistence;
using Rentar.Shared.Infrastructure.Persistence.Seeding;
using Rentar.Shared.Presentation.Endpoints;
using Rentar.Shared.Presentation.Errors;
using Rentar.Shared.Presentation.Json;
using Rentar.Shared.Presentation.Maintenance;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Each module registers its own context, services and endpoints; the host only composes them.
IModule[] modules =
[
    new IdentityModule(),
    new FleetModule(),
    new CompaniesModule(),
    new CustomersModule(),
    new RentalsModule(),
    new PaymentsModule(),
    new FindeksModule()
];

builder.AddObservability();

builder.Services.AddSharedInfrastructure();
builder.Services.AddApiErrorHandling();
builder.Services.AddApiJson();
builder.Services.AddApiMaintenance();

foreach (var module in modules)
{
    module.AddServices(builder.Services, builder.Configuration);
}

builder.Host
    .UseServiceProviderFactory(new AutofacServiceProviderFactory())
    .ConfigureContainer<ContainerBuilder>(container =>
    {
        // Once for all modules: it wraps every handler in the container.
        container.RegisterUseCaseValidation();

        foreach (var module in modules)
        {
            module.ConfigureContainer(container);
        }
    });

builder.Services.AddAuthorization();

// The browser apps allowed to call the API, e.g. the Angular dev server.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()));

builder.Services.AddVersionedOpenApi(1, 2);
builder.Services.AddApiVersioning(options =>
{
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
    options.ReportApiVersions = true;
});

var app = builder.Build();

// Refuses to start without a connection string, instead of failing on the first query.
_ = DatabaseConnection.Resolve(app.Configuration);

ServiceTool.Initialize(app.Services);

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.MigrateModuleDatabasesAsync();
}

await app.Services.SeedDevelopmentDataAsync(app.Lifetime.ApplicationStopping);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference("/docs", options => options
            .AddDocument("v2", "Rentar API v2", isDefault: true)
            .AddDocument("v1", "Rentar API v1"))
        .AllowAnonymous();
}

app.UseApiErrorHandling();

app.UseCors();

app.UseStaticFiles();

app.UseApiMaintenance();

app.UseAuthentication();

app.UseAuthorization();

app.MapEndpoints();

app.MapHealthEndpoints();

await app.RunAsync();

/// <summary>
/// Exposed so <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests can boot this host.
/// </summary>
public partial class Program;
