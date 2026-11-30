using Microsoft.Extensions.Configuration;

namespace Rentar.Shared.Infrastructure.Caching;

/// <summary>How the cache uses memory and Redis, bound from <c>Caching</c>. Read once, when the host starts.</summary>
public sealed class CachingOptions
{
    public const string SectionName = "Caching";

    /// <summary>
    /// How many answers each host keeps in memory. A client can ask for as many distinct pages as it likes, each a
    /// separate answer, so without a limit it could grow the host's memory without bound. Once the limit is reached, a
    /// new answer is not kept in memory until the host has dropped the least recently used ones.
    /// </summary>
    public int MemoryEntryLimit { get; set; } = 1_000;

    /// <summary>
    /// How long a host waits on Redis to connect and for each read or write. A read that takes longer counts as a miss,
    /// so the query runs against the database. A write that fails is retried once Redis is usable again.
    /// </summary>
    public TimeSpan RedisTimeout { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How long a host leaves Redis and the backplane alone after either fails, rather than wait out
    /// <see cref="RedisTimeout"/> on every request. The writes and notifications it skips meanwhile are sent once the
    /// time is up and Redis answers again.
    /// </summary>
    public TimeSpan RedisCircuitBreakerDuration { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>The configured options. A host with a limit or a duration that is not positive refuses to start.</summary>
    public static CachingOptions Resolve(IConfiguration configuration)
    {
        var options = configuration.GetSection(SectionName).Get<CachingOptions>() ?? new CachingOptions();
        if (options.MemoryEntryLimit <= 0 || options.RedisTimeout <= TimeSpan.Zero || options.RedisCircuitBreakerDuration <= TimeSpan.Zero)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(MemoryEntryLimit)}, {SectionName}:{nameof(RedisTimeout)} and " +
                $"{SectionName}:{nameof(RedisCircuitBreakerDuration)} must be positive.");
        }

        return options;
    }
}
