using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Rentar.Shared.Infrastructure.Persistence;
using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace Rentar.Api.IntegrationTests;

public class ObservabilityTests(RentarApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthEndpoints_AnswerHealthy_WithoutAToken(string path)
    {
        var response = await Client.GetJsonAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.ReadTextAsync());
    }

    [Fact]
    public async Task Readiness_AnswersUnavailable_WhileTheDatabaseIsUnreachable()
    {
        // The connection string is read when the host is built, so this test needs one of its own.
        await using var app = Factory.WithWebHostBuilder(builder => builder.UseSetting(
            $"ConnectionStrings:{DatabaseConnection.ConnectionStringName}",
            "Host=127.0.0.1;Port=1;Database=rentar;Username=rentar;Password=rentar;Timeout=2"));
        using var client = app.CreateClient();

        var ready = await client.GetJsonAsync("/health/ready");
        var live = await client.GetJsonAsync("/health/live");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("Unhealthy", await ready.ReadTextAsync());
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }

    [Fact]
    public void TheHost_CollectsTracesAndMetrics()
    {
        Assert.NotNull(Factory.Services.GetService<TracerProvider>());
        Assert.NotNull(Factory.Services.GetService<MeterProvider>());
    }
}
