using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using System.Text.Json;
using ZiggyCreatures.Caching.Fusion;

namespace Rentar.Shared.Infrastructure.Caching;

public static class CachingServiceCollectionExtensions
{
    /// <summary>The name of the connection string Redis is reached with: <c>ConnectionStrings:Redis</c>.</summary>
    public const string RedisConnectionStringName = "Redis";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// FusionCache, which cached queries answer from. Each host keeps answers in memory (L1), up to
        /// <see cref="CachingOptions.MemoryEntryLimit"/>. With a Redis connection string, every host also shares them
        /// through Redis (L2), and a Redis backplane tells the other hosts to drop what they keep in memory for an entry
        /// one host changed or removed. Without one, each host caches on its own, which suits a single host only.
        /// </summary>
        public IServiceCollection AddCaching(IConfiguration configuration)
        {
            var settings = CachingOptions.Resolve(configuration);

            var cache = services.AddFusionCache()
                .WithOptions(options =>
                {
                    // Only Redis's own errors open the breakers; a read that times out is just a miss.
                    options.DistributedCacheCircuitBreakerDuration = settings.RedisCircuitBreakerDuration;
                    options.BackplaneCircuitBreakerDuration = settings.RedisCircuitBreakerDuration;
                    options.DefaultEntryOptions.DistributedCacheHardTimeout = settings.RedisTimeout;
                    // Each answer counts once against the memory limit. FusionCache sizes its own tag entries itself.
                    options.DefaultEntryOptions.Size = 1;
                })
                .WithMemoryCache(_ => new MemoryCache(new MemoryCacheOptions { SizeLimit = settings.MemoryEntryLimit }))
                // Keeps Rentar's keys, and the tags it invalidates, apart from other applications' in a shared Redis.
                .WithCacheKeyPrefix("rentar:")
                // A value tuple keeps its values in fields, which System.Text.Json skips by default: a cached (a, b)
                // would come back from Redis, or from an auto-cloned copy, as (default, default).
                .WithSystemTextJsonSerializer(new JsonSerializerOptions { IncludeFields = true });

            var redis = configuration.GetConnectionString(RedisConnectionStringName);
            if (!string.IsNullOrWhiteSpace(redis))
            {
                services.AddStackExchangeRedisCache(options => options.ConfigurationOptions = RedisOptions(redis, settings.RedisTimeout));
                cache
                    .WithRegisteredDistributedCache()
                    .WithStackExchangeRedisBackplane(options => options.ConfigurationOptions = RedisOptions(redis, settings.RedisTimeout));
            }

            return services;
        }
    }

    /// <summary>
    /// The connection string's options, with every timeout set to <paramref name="timeout"/>, replacing any the string
    /// sets. FusionCache bounds reads with its own timeout, but waits on writes for as long as the Redis client does, and
    /// only the client's errors open its breaker. A host also starts while Redis is down: the client keeps reconnecting.
    /// </summary>
    private static ConfigurationOptions RedisOptions(string connectionString, TimeSpan timeout)
    {
        var options = ConfigurationOptions.Parse(connectionString);
        var milliseconds = (int)timeout.TotalMilliseconds;
        options.ConnectTimeout = milliseconds;
        options.AsyncTimeout = milliseconds;
        options.SyncTimeout = milliseconds;
        options.AbortOnConnectFail = false;
        return options;
    }
}
