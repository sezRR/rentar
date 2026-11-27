using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Npgsql;
using Rentar.Modules.Identity.Application.Auth.Queries;
using Rentar.Modules.Identity.Infrastructure.Security;
using System;
using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace Rentar.Api.IntegrationTests.V2;

/// <summary>
/// Passwords are stored as PBKDF2 hashes in ASP.NET Core Identity's v3 format. Hashes stored before, one HMAC-SHA512
/// keyed by a salt, still sign their users in, once: that sign-in replaces them.
/// </summary>
public class PasswordHashingTests(RentarApiFactory factory) : V2TestBase(factory)
{
    private const string Email = "driver@example.com";

    /// <summary>The first byte of an Identity v3 hash.</summary>
    private const byte IdentityV3 = 0x01;

    private const int IterationCount = RentarApiFactory.PasswordIterationCount;

    [Fact]
    public async Task Register_StoresAPbkdf2Hash_ThatCarriesItsOwnSalt()
    {
        await CreateUserAsync(Email);

        var (hash, salt) = await StoredPasswordAsync();

        Assert.Empty(salt);
        Assert.Equal(IdentityV3, hash[0]);
        Assert.Equal(IterationCount, IterationCountOf(hash));
    }

    [Fact]
    public void TheHost_HashesWithOwaspsIterationCount()
    {
        // The test host hashes with fewer, so the suite stays fast; this is the count every other host uses.
        var hash = new Pbkdf2PasswordHasher().Hash(Password).Hash;

        Assert.Equal(IdentityV3, hash[0]);
        Assert.Equal(210_000, IterationCountOf(hash));
    }

    [Fact]
    public async Task Register_SaltsEveryHash()
    {
        await CreateUserAsync(Email);
        await CreateUserAsync("other@example.com");

        var (first, _) = await StoredPasswordAsync();
        var (second, _) = await StoredPasswordAsync("other@example.com");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task SignIn_WithALegacyHash_Succeeds_AndReplacesItWithAPbkdf2Hash()
    {
        var user = await CreateUserAsync(Email);
        var salt = RandomNumberGenerator.GetBytes(128);
        await StorePasswordAsync(user.Id, LegacyHash(Password, salt), salt);

        await SignInAsync(Email);

        var (hash, storedSalt) = await StoredPasswordAsync();
        Assert.Empty(storedSalt);
        Assert.Equal(IdentityV3, hash[0]);
        Assert.Equal(IterationCount, IterationCountOf(hash));

        await SignInAsync(Email);
    }

    [Fact]
    public async Task SignIn_WithALegacyHash_AndAWrongPassword_IsUnauthorized_AndKeepsTheHash()
    {
        var user = await CreateUserAsync(Email);
        var salt = RandomNumberGenerator.GetBytes(128);
        var legacy = LegacyHash(Password, salt);
        await StorePasswordAsync(user.Id, legacy, salt);

        var response = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, "wrong-password"));

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized);
        await AssertStoredAsync(legacy, salt);
    }

    [Fact]
    public async Task SignIn_WithAStoredLegacyHashShorterThanAHash_IsUnauthorized()
    {
        // The first bytes of the right hash: the byte-by-byte comparison this replaced read past their end and answered 500.
        var user = await CreateUserAsync(Email);
        var salt = RandomNumberGenerator.GetBytes(128);
        await StorePasswordAsync(user.Id, LegacyHash(Password, salt)[..10], salt);

        var response = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, Password));

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SignIn_WithATruncatedPbkdf2Hash_IsUnauthorized()
    {
        var user = await CreateUserAsync(Email);
        var (hash, salt) = await StoredPasswordAsync();
        await StorePasswordAsync(user.Id, hash[..20], salt);

        var response = await Client.PostJsonAsync("/api/v2/auth/tokens", new VerifyCredentialsQuery(Email, Password));

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SignIn_WithAPbkdf2HashOfFewerIterations_ReplacesItWithOneOfTheCurrentCount()
    {
        var user = await CreateUserAsync(Email);
        var weaker = new PasswordHasher<object>(Options.Create(new PasswordHasherOptions { IterationCount = IterationCount / 2 }));
        await StorePasswordAsync(user.Id, Convert.FromBase64String(weaker.HashPassword(null!, Password)), []);

        await SignInAsync(Email);

        Assert.Equal(IterationCount, IterationCountOf((await StoredPasswordAsync()).Hash));
    }

    [Fact]
    public async Task SignIn_WithACurrentHash_LeavesItAsItIs()
    {
        await CreateUserAsync(Email);
        var (hash, salt) = await StoredPasswordAsync();

        await SignInAsync(Email);

        await AssertStoredAsync(hash, salt);
    }

    [Fact]
    public async Task V1Add_KeepsTheLegacyHashItIsGiven_UntilItsUserSignsIn()
    {
        var salt = RandomNumberGenerator.GetBytes(128);
        var legacy = LegacyHash(Password, salt);
        var add = await Client.PostJsonAsync("/api/v1/users/add", new
        {
            firstName = "Ada",
            lastName = "Lovelace",
            email = Email,
            passwordHash = legacy,
            passwordSalt = salt,
            status = true
        });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        await AssertStoredAsync(legacy, salt);

        await SignInAsync(Email);

        Assert.Empty((await StoredPasswordAsync()).Salt);
    }

    /// <summary>A hash the way passwords were hashed before PBKDF2.</summary>
    private static byte[] LegacyHash(string password, byte[] salt)
    {
        return HMACSHA512.HashData(salt, Encoding.UTF8.GetBytes(password));
    }

    /// <summary>Read from an Identity v3 hash: format, PRF, iteration count, salt length, salt, subkey.</summary>
    private static int IterationCountOf(byte[] hash)
    {
        return (int)BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(5, 4));
    }

    private async Task AssertStoredAsync(byte[] hash, byte[] salt)
    {
        var stored = await StoredPasswordAsync();
        Assert.Equal(hash, stored.Hash);
        Assert.Equal(salt, stored.Salt);
    }

    private async Task<(byte[] Hash, byte[] Salt)> StoredPasswordAsync(string email = Email)
    {
        await using var connection = new NpgsqlConnection(Factory.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            """SELECT "PasswordHash", "PasswordSalt" FROM identity."Users" WHERE "Email" = @email""",
            connection);
        command.Parameters.AddWithValue("email", email);

        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        return ((byte[])reader[0], (byte[])reader[1]);
    }

    private async Task StorePasswordAsync(int userId, byte[] hash, byte[] salt)
    {
        await using var connection = new NpgsqlConnection(Factory.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            """UPDATE identity."Users" SET "PasswordHash" = @hash, "PasswordSalt" = @salt WHERE "Id" = @id""",
            connection);
        command.Parameters.AddWithValue("hash", hash);
        command.Parameters.AddWithValue("salt", salt);
        command.Parameters.AddWithValue("id", userId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
    }
}
