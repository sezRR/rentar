using Microsoft.EntityFrameworkCore;
using Rentar.Modules.Rentals.Domain;
using Rentar.Shared.Infrastructure.Messaging;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Rentals.Infrastructure.Persistence;

public class RentalsDbContext(DbContextOptions<RentalsDbContext> options) : DbContext(options)
{
    public const string Schema = "rentals";

    public DbSet<Rental> Rentals { get; set; }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseTimestampWithoutTimeZone();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.HasPostgresExtension("btree_gist");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RentalsDbContext).Assembly);
        modelBuilder.MapMessaging();
    }
}
