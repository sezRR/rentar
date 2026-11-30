using Asp.Versioning;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Rentar.Shared.Presentation.Endpoints;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;

namespace Rentar.Shared.Presentation.RateLimiting;

public static class RateLimitingExtensions
{
    private const string Message = "Too many requests. Try again later.";
    private static readonly ApiVersion V1 = new(1, 0);

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Limits every versioned API endpoint to <see cref="RateLimitingOptions.PermitLimit"/> requests per client in
        /// each <see cref="RateLimitingOptions.Window"/>, and refuses the rest with 429 and a <c>Retry-After</c> header:
        /// a problem for v2, v1's <c>{ success, message, data }</c> body for v1. Health checks, the API reference and
        /// static files are not limited. A client is the signed-in user, or else the address the request came from.
        /// </summary>
        /// <remarks>
        /// A client's limit is set when its first request in a while arrives; changed options apply to clients from
        /// then on.
        /// </remarks>
        public IServiceCollection AddApiRateLimiting()
        {
            services.AddOptions<RateLimitingOptions>()
                .BindConfiguration(RateLimitingOptions.SectionName)
                .Validate(options => options.PermitLimit > 0, "RateLimiting:PermitLimit must be positive.")
                .Validate(options => options.Window > TimeSpan.Zero, "RateLimiting:Window must be positive.")
                .ValidateOnStart();

            services.AddRateLimiter(limiter =>
            {
                limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    var settings = context.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitingOptions>>().CurrentValue;
                    if (!settings.Enabled || context.GetEndpoint()?.Metadata.GetMetadata<ApiVersionMetadata>() is null)
                    {
                        return RateLimitPartition.GetNoLimiter(string.Empty);
                    }

                    return RateLimitPartition.GetFixedWindowLimiter(ClientOf(context), _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.PermitLimit,
                        Window = settings.Window,
                        QueueLimit = 0
                    });
                });
                limiter.OnRejected = (rejected, cancellationToken) => RejectAsync(rejected.HttpContext, rejected.Lease);
            });

            return services;
        }
    }

    extension(IApplicationBuilder app)
    {
        /// <summary>Place after authentication, so a signed-in user is counted as themselves rather than by address.</summary>
        public IApplicationBuilder UseApiRateLimiting()
        {
            return app.UseRateLimiter();
        }
    }

    /// <summary>
    /// The signed-in user, so users behind one address (an office, a carrier's NAT) do not share a limit, or else the
    /// address the request came from. An IPv6 address counts by its /64 network, which one client is usually given
    /// whole, so it cannot get a fresh limit by changing addresses within it.
    /// </summary>
    private static string ClientOf(HttpContext context)
    {
        if (context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } user)
        {
            return $"user:{user}";
        }

        var address = context.Connection.RemoteIpAddress;
        if (address is { IsIPv4MappedToIPv6: true })
        {
            address = address.MapToIPv4();
        }

        if (address is { AddressFamily: AddressFamily.InterNetworkV6 })
        {
            var bytes = address.GetAddressBytes();
            Array.Clear(bytes, 8, 8);
            address = new IPAddress(bytes);
        }

        return $"address:{address}";
    }

    private static async ValueTask RejectAsync(HttpContext context, RateLimitLease lease)
    {
        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        var version = context.GetEndpoint()?.Metadata.GetMetadata<ApiVersionMetadata>();
        IResult response = version is not null && version.IsMappedTo(V1)
            ? TypedResults.Json(new V1Response<object?>(null, false, Message), statusCode: StatusCodes.Status429TooManyRequests)
            : TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests, detail: Message);

        await response.ExecuteAsync(context);
    }
}
