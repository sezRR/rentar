namespace Rentar.Shared.Presentation.RateLimiting;

/// <summary>How many API requests each client may send, bound from <c>RateLimiting</c>.</summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public bool Enabled { get; set; } = true;

    /// <summary>Requests one client may send in each <see cref="Window"/>; the ones past it are refused with 429.</summary>
    public int PermitLimit { get; set; } = 100;

    /// <summary>
    /// The fixed window <see cref="PermitLimit"/> counts in. A client's count starts with its first request and resets
    /// when its window ends.
    /// </summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}
