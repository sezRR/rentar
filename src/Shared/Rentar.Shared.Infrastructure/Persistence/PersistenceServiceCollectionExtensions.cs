using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rentar.Shared.Application.Data;
using System.Reflection;

namespace Rentar.Shared.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers a module's own context, bound to its own schema, and its unit of work. The connection string is
        /// read when the first context is created, so configuration added late (for example by tests) still applies.
        /// </summary>
        /// <remarks>
        /// The factory also registers the context itself for each scope, which the module's repositories, message store
        /// and unit of work share. Work outside a use case, e.g. migrations, creates contexts from the factory. The unit
        /// of work is keyed by <paramref name="applicationAssembly"/>, the module's Application assembly, where
        /// <see cref="IUnitOfWorkResolver"/> looks for it by a use case's type.
        /// </remarks>
        public IServiceCollection AddModuleDbContext<TContext>(string schema, Assembly applicationAssembly)
            where TContext : DbContext
        {
            services.AddDbContextFactory<TContext>((serviceProvider, options) =>
                options.UseModuleNpgsql(DatabaseConnection.Resolve(serviceProvider.GetRequiredService<IConfiguration>()), schema));

            services.AddSingleton<IModuleDatabase>(serviceProvider =>
                new ModuleDatabase<TContext>(serviceProvider.GetRequiredService<IDbContextFactory<TContext>>(), schema));

            services.AddScoped<ModuleUnitOfWork<TContext>>();
            services.AddScoped<IModuleUnitOfWork>(serviceProvider => serviceProvider.GetRequiredService<ModuleUnitOfWork<TContext>>());
            services.AddKeyedScoped<IUnitOfWork>(applicationAssembly, (serviceProvider, _) =>
                serviceProvider.GetRequiredService<ModuleUnitOfWork<TContext>>());
            services.TryAddScoped<IUnitOfWorkResolver, UnitOfWorkResolver>();

            return services;
        }
    }

    extension(IServiceProvider serviceProvider)
    {
        /// <summary>
        /// Applies the pending migrations of every module, one schema after the other.
        /// </summary>
        public async Task MigrateModuleDatabasesAsync(CancellationToken cancellationToken = default)
        {
            foreach (var database in serviceProvider.GetServices<IModuleDatabase>().OrderBy(d => d.Schema))
            {
                await database.MigrateAsync(cancellationToken);
            }
        }
    }
}
