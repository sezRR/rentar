using Microsoft.Extensions.Configuration;
using System;

namespace Rentar.Shared.Infrastructure.Persistence;

/// <summary>
/// Every module keeps its tables in its own schema of one PostgreSQL database, reached through one connection string.
/// </summary>
public static class DatabaseConnection
{
    public const string ConnectionStringName = "RentarDb";

    /// <summary>
    /// The configured connection string. A host without one refuses to start rather than guess a database.
    /// </summary>
    public static string Resolve(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException(
                $"No connection string is configured. Set ConnectionStrings:{ConnectionStringName} (environment variable ConnectionStrings__{ConnectionStringName}).")
            : connectionString;
    }
}
