using Microsoft.Extensions.DependencyInjection;
using Rentar.Shared.Infrastructure.Caching;
using Xunit;
using ZiggyCreatures.Caching.Fusion;

namespace Rentar.Api.IntegrationTests;

public class CacheMemoryTests(RentarApiFactory factory) : IntegrationTestBase(factory)
{
    /// <summary>
    /// A client can ask for as many distinct pages as it likes; the host's memory keeps no more of them than its limit.
    /// </summary>
    [Fact]
    public async Task AHost_KeepsNoMoreAnswersInMemoryThanItsLimit()
    {
        // Without Redis, so an answer the memory did not keep is not found at all.
        await using var host = Factory.WithWebHostBuilder(builder => builder
            .UseSetting($"ConnectionStrings:{CachingServiceCollectionExtensions.RedisConnectionStringName}", "")
            .UseSetting($"{CachingOptions.SectionName}:{nameof(CachingOptions.MemoryEntryLimit)}", "2"));
        var cache = host.Services.GetRequiredService<IFusionCache>();
        var keys = Enumerable.Range(1, 5).Select(i => $"memory-limit-test:{i}").ToList();

        foreach (var key in keys)
        {
            await cache.SetAsync(key, key, token: TestContext.Current.CancellationToken);
        }

        var kept = 0;
        foreach (var key in keys)
        {
            if ((await cache.TryGetAsync<string>(key, token: TestContext.Current.CancellationToken)).HasValue)
            {
                kept++;
            }
        }

        Assert.InRange(kept, 1, 2);
    }
}
