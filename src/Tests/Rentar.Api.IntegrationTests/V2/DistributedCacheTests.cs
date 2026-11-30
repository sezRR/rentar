using Npgsql;
using Rentar.Modules.Fleet.Presentation.Endpoints.V2;
using Rentar.Shared.Infrastructure.Caching;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace Rentar.Api.IntegrationTests.V2;

/// <summary>
/// Every host answers cached queries from the same Redis, as the hosts of one deployment do, and a change made through
/// one of them reaches the answers the others keep in memory. A host whose Redis hangs keeps answering.
/// </summary>
public class DistributedCacheTests(RentarApiFactory factory) : V2TestBase(factory)
{
    [Fact]
    public async Task ACachedAnswer_IsSharedByEveryHost_UntilAChangeThroughAnyOfThemDropsIt()
    {
        var car = await CreateCarAsync();
        var byBrand = $"/api/v2/cars?brandId={car.BrandId}";
        Assert.Equal(["Corolla 1.6"], await DescriptionsAsync(Client, byBrand));

        await ChangeDescriptionsBehindTheApiAsync("Changed in the database");

        // Answered from this host's memory, which now also knows the tag the answer is cached under.
        Assert.Equal(["Corolla 1.6"], await DescriptionsAsync(Client, byBrand));

        // A second host, with nothing in memory yet, answers from what the first one left in Redis.
        await using var secondHost = Factory.WithWebHostBuilder(_ => { });
        using var second = secondHost.CreateClient();
        Assert.Equal(["Corolla 1.6"], await DescriptionsAsync(second, byBrand));

        var renamed = await second.PutJsonAsync($"/api/v2/colors/{car.ColorId}", new ColorRequest("Crimson"));
        Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);

        Assert.Equal(["Changed in the database"], await DescriptionsAsync(second, byBrand));
        // The backplane tells the first host in the background, so its memory may answer the old list for a moment.
        Assert.Equal(["Changed in the database"], await DescriptionsOnceSettledAsync(Client, byBrand, ["Changed in the database"]));
    }

    [Fact]
    public async Task AHostWhoseRedisStopsAnswering_AnswersFromTheDatabase_AndSoonStopsWaitingOnRedis()
    {
        var car = await CreateCarAsync();

        // Takes connections and never answers, as a Redis that hangs does.
        using var hungRedis = new TcpListener(IPAddress.Loopback, 0);
        hungRedis.Start();
        var port = ((IPEndPoint)hungRedis.LocalEndpoint).Port;

        await using var host = Factory.WithWebHostBuilder(builder => builder.UseSetting(
            $"ConnectionStrings:{CachingServiceCollectionExtensions.RedisConnectionStringName}", $"127.0.0.1:{port}"));
        using var client = host.CreateClient();

        // Waits on Redis no longer than its timeouts allow: about four seconds here, where the client's defaults took 27.
        var first = Stopwatch.StartNew();
        Assert.Equal(["Corolla 1.6"], await DescriptionsAsync(client, $"/api/v2/cars?brandId={car.BrandId}"));
        Assert.InRange(first.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(10));

        // Another query, which misses the memory cache: the open breaker answers it from the database without asking
        // Redis, where the client's defaults took 12 seconds.
        var second = Stopwatch.StartNew();
        Assert.Equal(["Corolla 1.6"], await DescriptionsAsync(client, $"/api/v2/cars?brandId={car.BrandId}&limit=10"));
        Assert.InRange(second.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
    }

    /// <summary>Changes every car's description in the database directly, so nothing clears the cache.</summary>
    private async Task ChangeDescriptionsBehindTheApiAsync(string description)
    {
        await using var connection = new NpgsqlConnection(Factory.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("""UPDATE fleet."Cars" SET "Description" = @description""", connection);
        command.Parameters.AddWithValue("description", description);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// The list's descriptions once they are <paramref name="expected"/>, or what they still are after five seconds.
    /// </summary>
    private static async Task<List<string>> DescriptionsOnceSettledAsync(HttpClient client, string url, List<string> expected)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            var descriptions = await DescriptionsAsync(client, url);
            if (descriptions.SequenceEqual(expected) || waited.Elapsed > TimeSpan.FromSeconds(5))
            {
                return descriptions;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
        }
    }

    private static async Task<List<string>> DescriptionsAsync(HttpClient client, string url)
    {
        var response = await client.GetJsonAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cars = await response.ReadItemsAsync<CarResponse>();
        return cars.Select(c => c.Description).Order().ToList();
    }
}
