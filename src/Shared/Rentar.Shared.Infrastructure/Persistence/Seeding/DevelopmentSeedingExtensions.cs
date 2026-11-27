using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace Rentar.Shared.Infrastructure.Persistence.Seeding;

public static partial class DevelopmentSeedingExtensions
{
    extension(IServiceProvider services)
    {
        /// <summary>
        /// Seeds only Development hosts that opted in. Run after migrations and before serving requests.
        /// The whole run commits together, and a database lock serializes hosts that start at the same time.
        /// </summary>
        public async Task SeedDevelopmentDataAsync(CancellationToken cancellationToken = default)
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment()
                || !configuration.GetValue<bool>("Database:SeedOnStartup"))
            {
                return;
            }

            await using var scope = services.CreateAsyncScope();
            var seeders = scope.ServiceProvider.GetServices<IDevelopmentDataSeeder>().OrderBy(seeder => seeder.Order).ToList();

            // One connection and transaction for every module: the module contexts run on it, and the use cases the
            // seeders call join it. The lock, released with the transaction, makes hosts that start together take turns.
            await using var connection = new NpgsqlConnection(DatabaseConnection.Resolve(configuration));
            await connection.OpenAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            await using (var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock(72636874617201)", connection, transaction))
            {
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            var unitsOfWork = scope.ServiceProvider.GetServices<IModuleUnitOfWork>().ToList();
            foreach (var unitOfWork in unitsOfWork)
            {
                await unitOfWork.UseExternalTransactionAsync(connection, transaction, cancellationToken);
            }

            var committed = false;
            try
            {
                var context = new DevelopmentSeedContext();
                foreach (var seeder in seeders)
                {
                    await seeder.SeedAsync(context, cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
                committed = true;
            }
            finally
            {
                foreach (var unitOfWork in unitsOfWork)
                {
                    await unitOfWork.EndExternalTransactionAsync(committed);
                }
            }

            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DevelopmentSeeding");
            LogSeeded(logger, seeders.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Development demo data is ready ({Modules} modules). Existing records were preserved.")]
    private static partial void LogSeeded(ILogger logger, int modules);
}
