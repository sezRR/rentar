using Rentar.Modules.Identity.Application;
using Rentar.Modules.Identity.Application.Auth;
using Rentar.Modules.Identity.Application.Auth.Queries;
using Rentar.Modules.Identity.Presentation.Endpoints.V2;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Globalization;
using System.Security.Claims;
using System.Net;
using Xunit;

namespace Rentar.Api.IntegrationTests.V2;

public class UsersEndpointsTests(RentarApiFactory factory) : V2TestBase(factory)
{
    private const string Email = "driver@example.com";

    [Fact]
    public async Task Create_AnswersCreated_WithoutThePasswordHashOrSalt()
    {
        var response = await Client.PostJsonAsync("/api/v2/users", new UserRequest("Sezer", "Tetik", Email, Password));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.ReadTextAsync();
        Assert.DoesNotContain("password", json, System.StringComparison.OrdinalIgnoreCase);

        var user = await response.ReadAsAsync<UserResponse>();
        Assert.Equal(new UserResponse(user.Id, "Sezer", "Tetik", Email, true), user);
        Assert.Equal($"/api/v2/users/{user.Id}", response.Headers.Location?.OriginalString);

        var fetched = await Client.GetJsonAsync($"/api/v2/users/{user.Id}");
        Assert.DoesNotContain("password", await fetched.ReadTextAsync(), System.StringComparison.OrdinalIgnoreCase);
        Assert.Equal(user, await fetched.ReadAsAsync<UserResponse>());
    }

    [Fact]
    public async Task Create_WithoutAValidEmailOrAPassword_ReturnsValidationProblem()
    {
        var response = await Client.PostJsonAsync("/api/v2/users", new UserRequest("Sezer", "Tetik", "not-an-email", ""));

        await AssertValidationProblemAsync(response, "email", "password");
    }

    [Fact]
    public async Task Create_WithAnEmailAlreadyInUse_IsAConflict()
    {
        await CreateUserAsync(Email);

        var response = await Client.PostJsonAsync("/api/v2/users", new UserRequest("Other", "Driver", Email, Password));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, Messages.UserAlreadyExists);
    }

    [Fact]
    public async Task Create_WithoutAName_ReturnsValidationProblem()
    {
        var response = await Client.PostJsonAsync("/api/v2/users", new UserRequest("", "", Email, Password));

        await AssertValidationProblemAsync(response, "firstName", "lastName");
    }

    [Fact]
    public async Task GetAll_FiltersByEmail()
    {
        FreezeClockAtNoon();
        await CreateUserAsync("low@example.com", "Low");
        await CreateUserAsync("high@example.com", "High");

        Assert.Equal(["High", "Low"], await FirstNamesAsync("/api/v2/users"));
        Assert.Equal(["Low"], await FirstNamesAsync("/api/v2/users?email=low@example.com"));
        Assert.Empty(await FirstNamesAsync("/api/v2/users?email=nobody@example.com"));
    }

    [Fact]
    public async Task Update_ReplacesTheUser_IncludingThePassword()
    {
        var user = await CreateUserAsync(Email);

        var response = await Client.PutJsonAsync($"/api/v2/users/{user.Id}", new UserRequest("Sezen", "Tetik", Email, "N3wPassw0rd!"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var fetched = await (await Client.GetJsonAsync($"/api/v2/users/{user.Id}")).ReadAsAsync<UserResponse>();
        Assert.Equal("Sezen", fetched.FirstName);

        var withNewPassword = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, "N3wPassw0rd!"));
        var withOldPassword = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, Password));
        Assert.Equal(HttpStatusCode.OK, withNewPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withOldPassword.StatusCode);
    }

    [Fact]
    public async Task Update_OfAnInactiveUser_KeepsThemInactive()
    {
        var user = await CreateUserAsync(Email);
        await DeactivateUserAsync(user.Id);

        var response = await Client.PutJsonAsync($"/api/v2/users/{user.Id}", new UserRequest("Sezen", "Tetik", Email, Password));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var fetched = await (await Client.GetJsonAsync($"/api/v2/users/{user.Id}")).ReadAsAsync<UserResponse>();
        Assert.Equal("Sezen", fetched.FirstName);
        Assert.False(fetched.Status);
    }

    [Fact]
    public async Task Update_ToAnEmailAnotherUserHas_IsAConflict()
    {
        await CreateUserAsync("taken@example.com");
        var user = await CreateUserAsync(Email);

        var response = await Client.PutJsonAsync($"/api/v2/users/{user.Id}", new UserRequest("Sezer", "Tetik", "taken@example.com", Password));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, Messages.UserAlreadyExists);
        Assert.Equal(Email, (await (await Client.GetJsonAsync($"/api/v2/users/{user.Id}")).ReadAsAsync<UserResponse>()).Email);
    }

    [Fact]
    public async Task CreateToken_CarriesTheOperationClaimsGrantedToTheUser()
    {
        var user = await CreateUserAsync(Email);
        var other = await CreateUserAsync("other@example.com");
        await Factory.GrantAsync(user.Id, "admin", "car.add");
        await Factory.GrantAsync(other.Id, "admin", "customer");

        var response = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, Password));
        var token = new JsonWebTokenHandler().ReadJsonWebToken((await response.ReadAsAsync<AccessToken>()).Token);

        Assert.Equal(["admin", "car.add"], token.Claims.Where(c => c.Type is "role" or ClaimTypes.Role).Select(c => c.Value).Order());
    }

    [Fact]
    public async Task CreateToken_IsAnHs256Jwt_NamingTheUser_UntilItsExpirationInUtc()
    {
        var user = await CreateUserAsync(Email);

        var response = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, Password));
        var accessToken = await response.ReadAsAsync<AccessToken>();
        var token = new JsonWebTokenHandler().ReadJsonWebToken(accessToken.Token);

        // Clients decode the token themselves, so its claim names stay as they have always been.
        Assert.Equal(user.Id.ToString(CultureInfo.InvariantCulture), token.GetClaim(ClaimTypes.NameIdentifier).Value);
        Assert.Equal("Sezer Tetik", token.GetClaim(ClaimTypes.Name).Value);
        Assert.Equal(Email, token.GetClaim("email").Value);
        Assert.Equal("HS256", token.Alg);
        Assert.Equal(TimeSpan.Zero, accessToken.Expiration.Offset);
        Assert.Equal(new DateTimeOffset(token.ValidTo, TimeSpan.Zero).ToUnixTimeSeconds(), accessToken.Expiration.ToUnixTimeSeconds());
    }

    [Fact]
    public async Task UnknownUser_IsNotFound()
    {
        var get = await Client.GetJsonAsync("/api/v2/users/404");
        var put = await Client.PutJsonAsync("/api/v2/users/404", new UserRequest("Sezer", "Tetik", Email, Password));

        await AssertProblemAsync(get, HttpStatusCode.NotFound, "User 404 was not found.");
        await AssertProblemAsync(put, HttpStatusCode.NotFound, "User 404 was not found.");
    }

    [Fact]
    public async Task CreateToken_WithValidCredentials_ReturnsAnAccessToken()
    {
        await CreateUserAsync(Email);

        var response = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, Password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = await response.ReadAsAsync<AccessToken>();
        Assert.Equal(3, token.Token.Split('.').Length);
    }

    [Fact]
    public async Task CreateToken_GivesTheSameAnswerForAWrongPasswordAndAnUnknownEmail()
    {
        await CreateUserAsync(Email);

        var wrongPassword = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, "wrong-password"));
        var unknownEmail = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery("nobody@example.com", Password));

        const string detail = "Email or password is wrong.";
        await AssertProblemAsync(wrongPassword, HttpStatusCode.Unauthorized, detail);
        await AssertProblemAsync(unknownEmail, HttpStatusCode.Unauthorized, detail);
    }

    /// <summary>
    /// Every registration asks first whether the email is taken; registered at once, several can all hear it is free.
    /// The unique index refuses all but one, and those answer as a taken email does.
    /// </summary>
    [Fact]
    public async Task ConcurrentRegistrations_OfOneEmail_CreateOneUser_AndAnswerTheRestAConflict()
    {
        var responses = await ConcurrentlyAsync(Enumerable.Range(0, 6)
            .Select(index => (Func<Task<HttpResponseMessage>>)(() =>
                Client.PostJsonAsync("/api/v2/users", new UserRequest($"Driver{index}", "Tetik", Email, Password)))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.Created))
        {
            await AssertProblemAsync(refused, HttpStatusCode.Conflict, Messages.UserAlreadyExists);
        }

        Assert.Equal(1, await Factory.CountAsync($"""SELECT count(*) FROM identity."Users" WHERE "Email" = '{Email}'"""));
    }

    [Fact]
    public async Task ConcurrentUpdates_ToOneEmail_ChangeOneUser_AndAnswerTheRestAConflict()
    {
        var users = new List<UserResponse>();
        for (var index = 0; index < 6; index++)
        {
            users.Add(await CreateUserAsync($"driver{index}@example.com"));
        }

        var responses = await ConcurrentlyAsync(users.Select(user => (Func<Task<HttpResponseMessage>>)(() =>
            Client.PutJsonAsync($"/api/v2/users/{user.Id}", new UserRequest("Sezer", "Tetik", Email, Password)))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.NoContent);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.NoContent))
        {
            await AssertProblemAsync(refused, HttpStatusCode.Conflict, Messages.UserAlreadyExists);
        }

        Assert.Equal(1, await Factory.CountAsync($"""SELECT count(*) FROM identity."Users" WHERE "Email" = '{Email}'"""));
    }

    private async Task<List<string>> FirstNamesAsync(string url)
    {
        var response = await Client.GetJsonAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var users = await response.ReadItemsAsync<UserResponse>();
        return users.Select(u => u.FirstName).Order().ToList();
    }
}
