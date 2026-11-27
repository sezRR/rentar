using Rentar.Shared.Infrastructure.Persistence;
using System;
using System.Threading.Tasks;
using Xunit;

namespace Rentar.Api.IntegrationTests;

public class DatabaseConnectionTests(RentarApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AHostWithoutAConnectionString_RefusesToStart(string connectionString)
    {
        // The check runs while a host starts, so this test needs one of its own.
        await using var app = Factory.WithWebHostBuilder(builder =>
            builder.UseSetting($"ConnectionStrings:{DatabaseConnection.ConnectionStringName}", connectionString));

        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());
        Assert.Contains($"ConnectionStrings:{DatabaseConnection.ConnectionStringName}", error.Message);
    }
}
