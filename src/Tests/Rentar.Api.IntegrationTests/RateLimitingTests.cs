using Microsoft.AspNetCore.Mvc.Testing;
using Rentar.Api.IntegrationTests.V2;
using Rentar.Shared.Presentation.Endpoints;
using Rentar.Shared.Presentation.RateLimiting;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace Rentar.Api.IntegrationTests;

/// <summary>
/// The shared host runs without rate limiting, since every test client shares one address; each test here builds a
/// host of its own with a small limit, so it also starts with no requests counted.
/// </summary>
public class RateLimitingTests(RentarApiFactory factory) : V2TestBase(factory)
{
    private const string Message = "Too many requests. Try again later.";

    [Fact]
    public async Task AClientPastItsLimit_IsRefusedWithAProblem_AndWhenToRetry()
    {
        await using var host = LimitedTo(2);
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetJsonAsync("/api/v2/brands")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetJsonAsync("/api/v2/cars")).StatusCode);
        var refused = await client.GetJsonAsync("/api/v2/brands");

        await AssertProblemAsync(refused, HttpStatusCode.TooManyRequests, Message);
        Assert.InRange(refused.Headers.RetryAfter?.Delta ?? TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task AV1ClientPastItsLimit_KeepsTheV1Envelope()
    {
        await using var host = LimitedTo(1);
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetJsonAsync("/api/v1/brands/getall")).StatusCode);
        var refused = await client.GetJsonAsync("/api/v1/brands/getall");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        var body = await refused.ReadAsAsync<V1Response<object>>();
        Assert.False(body.Success);
        Assert.Null(body.Data);
        Assert.Equal(Message, body.Message);
        Assert.NotNull(refused.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task ASignedInUser_HasALimitOfTheirOwn_ApartFromTheirAddress()
    {
        // Signed in through the shared host, which does not count requests; the token is good on any host.
        await CreateUserAsync("driver@example.com");
        var token = await AccessTokenAsync("driver@example.com");
        await using var host = LimitedTo(1);
        using var anonymous = host.CreateClient();
        using var signedIn = host.CreateClient();
        signedIn.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetJsonAsync("/api/v2/brands")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await anonymous.GetJsonAsync("/api/v2/brands")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await signedIn.GetJsonAsync("/api/v2/brands")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await signedIn.GetJsonAsync("/api/v2/brands")).StatusCode);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthChecks_AreNotLimited(string path)
    {
        await using var host = LimitedTo(1);
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetJsonAsync("/api/v2/brands")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetJsonAsync("/api/v2/brands")).StatusCode);

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetJsonAsync(path)).StatusCode);
        }
    }

    private WebApplicationFactory<Program> LimitedTo(int permits)
    {
        return Factory.WithWebHostBuilder(builder => builder
            .UseSetting($"{RateLimitingOptions.SectionName}:{nameof(RateLimitingOptions.Enabled)}", "true")
            .UseSetting($"{RateLimitingOptions.SectionName}:{nameof(RateLimitingOptions.PermitLimit)}", permits.ToString(CultureInfo.InvariantCulture)));
    }
}
