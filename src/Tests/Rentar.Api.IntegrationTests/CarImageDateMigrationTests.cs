using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Rentar.Api.IntegrationTests.V2;
using Rentar.Modules.Fleet.Infrastructure.Persistence;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Rentar.Api.IntegrationTests;

/// <summary>
/// <c>StoreCarImageDatesInUtc</c> turns the host-local image dates stored before it into instants. The fleet schema is
/// stepped back to the migration before it, so the rows are stored the old way.
/// </summary>
public class CarImageDateMigrationTests(RentarApiFactory factory) : V2TestBase(factory)
{
    private const string MigrationBeforeUtcDates = "20261117120019_AddMessaging";

    [Fact]
    public async Task StoreCarImageDatesInUtc_KeepsTheMomentEachStoredImageWasUploadedAt()
    {
        var car = await CreateCarAsync();
        // One date in winter and one in summer, for hosts whose time zone observes daylight saving time.
        DateTime[] localDates = [new(2026, 1, 15, 10, 0, 0), new(2026, 7, 15, 10, 0, 0)];

        await using (var database = await NewFleetDatabaseAsync())
        {
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(MigrationBeforeUtcDates, TestContext.Current.CancellationToken);
            try
            {
                foreach (var localDate in localDates)
                {
                    await StoreOldImageAsync(car.Id, localDate);
                }
            }
            finally
            {
                await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
            }
        }

        var images = await (await Client.GetJsonAsync($"/api/v2/cars/{car.Id}/images")).ReadItemsAsync<CarImageBody>();

        var expected = localDates.Select(date => new DateTimeOffset(date, TimeZoneInfo.Local.GetUtcOffset(date)));
        Assert.Equal(expected, images.OrderBy(image => image.Id).Select(image => image.Date));
    }

    private async Task<FleetDbContext> NewFleetDatabaseAsync()
    {
        var contexts = Factory.Services.GetRequiredService<IDbContextFactory<FleetDbContext>>();
        return await contexts.CreateDbContextAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Stores an image dated in the host's local time, as images were before the migration.</summary>
    private async Task StoreOldImageAsync(int carId, DateTime localDate)
    {
        await using var connection = new NpgsqlConnection(Factory.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            """INSERT INTO fleet."CarImages" ("CarId", "ImagePath", "Date") VALUES (@carId, 'old.jpg', @date)""",
            connection);
        command.Parameters.AddWithValue("carId", carId);
        command.Parameters.Add(new NpgsqlParameter("date", NpgsqlTypes.NpgsqlDbType.Timestamp) { Value = localDate });
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
