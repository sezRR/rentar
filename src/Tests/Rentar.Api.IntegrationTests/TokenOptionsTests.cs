using Microsoft.Extensions.Options;
using Rentar.Modules.Identity.Infrastructure.Security;
using System;
using System.Threading.Tasks;
using Xunit;

namespace Rentar.Api.IntegrationTests;

public class TokenOptionsTests(RentarApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory]
    [InlineData("")]
    [InlineData("shorter-than-32-bytes")]
    public async Task AHostWithoutAStrongSigningKey_RefusesToStart(string securityKey)
    {
        // ValidateOnStart only runs while a host starts, so this test needs one of its own.
        await using var app = Factory.WithWebHostBuilder(builder =>
            builder.UseSetting($"{TokenOptions.SectionName}:{nameof(TokenOptions.SecurityKey)}", securityKey));

        var error = Assert.Throws<OptionsValidationException>(() => app.CreateClient());
        Assert.Contains("TokenOptions:SecurityKey", error.Message, StringComparison.Ordinal);
    }
}
