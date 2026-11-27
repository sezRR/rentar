using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;

namespace Rentar.Shared.Infrastructure.Persistence;

public static class ModuleDbContextOptions
{
    // Matches the defaults in docker-compose.yml, so `dotnet ef` runs without extra configuration.
    private const string DesignTimeDefault = "Host=localhost;Port=5432;Database=rentar;Username=rentar;Password=rentar";

    extension(DbContextOptionsBuilder builder)
    {
        /// <summary>
        /// Points a module context at PostgreSQL and keeps its migration history inside the module's own schema,
        /// so each module migrates independently of the others.
        /// </summary>
        /// <remarks>
        /// A context lives for one operation and writes set each entity's state themselves, so nothing a query loads is
        /// ever changed through it: queries skip change tracking.
        /// </remarks>
        public DbContextOptionsBuilder UseModuleNpgsql(string connectionString, string schema)
        {
            return builder
                .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema))
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        }
    }

    /// <summary>
    /// Options for <c>dotnet ef</c>, which builds a context without the host. The connection string comes
    /// from appsettings / environment variables of the working directory, falling back to the local default.
    /// </summary>
    public static DbContextOptions<TContext> ForDesignTime<TContext>(string schema) where TContext : DbContext
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var builder = new DbContextOptionsBuilder<TContext>();
        var connectionString = configuration.GetConnectionString(DatabaseConnection.ConnectionStringName);
        builder.UseModuleNpgsql(string.IsNullOrWhiteSpace(connectionString) ? DesignTimeDefault : connectionString, schema);
        return builder.Options;
    }
}
