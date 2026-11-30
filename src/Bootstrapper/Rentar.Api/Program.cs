using Asp.Versioning;
using Rentar.Api.Observability;
using Rentar.Api.OpenApi;
using Rentar.Modules.Companies.Infrastructure;
using Rentar.Modules.Customers.Infrastructure;
using Rentar.Modules.Findeks.Infrastructure;
using Rentar.Modules.Fleet.Infrastructure;
using Rentar.Modules.Identity.Infrastructure;
using Rentar.Modules.Payments.Infrastructure;
using Rentar.Modules.Rentals.Infrastructure;
using Rentar.Shared.Infrastructure;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Infrastructure.Persistence;
using Rentar.Shared.Infrastructure.Persistence.Seeding;
using Rentar.Shared.Presentation.Endpoints;
using Rentar.Shared.Presentation.Errors;
using Rentar.Shared.Presentation.Json;
using Rentar.Shared.Presentation.Maintenance;
using Rentar.Shared.Presentation.RateLimiting;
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

builder.Services.AddSharedInfrastructure(builder.Configuration);
builder.Services.AddApiErrorHandling();
builder.Services.AddApiJson();
builder.Services.AddApiMaintenance();
builder.Services.AddApiRateLimiting();

foreach (var module in modules)
{
    module.AddServices(builder.Services, builder.Configuration);
}

// Once for all modules, after they are added: it wraps every handler registered by then.
builder.Services.AddUseCasePipeline();

// Every environment: a singleton that captures a scoped service (a module context, a repository) fails at startup.
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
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

app.UseApiRateLimiting();

app.UseAuthorization();

app.MapEndpoints();

app.MapHealthEndpoints();

await app.RunAsync();

/// <summary>
/// Exposed so <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests can boot this host.
/// </summary>
public partial class Program;
