using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Rentar.Modules.Identity.Application.Common.Interfaces;
using Rentar.Modules.Identity.Domain;
using System;
using System.Security.Cryptography;
using System.Text;

namespace Rentar.Modules.Identity.Infrastructure.Security;

/// <summary>
/// Hashes passwords with ASP.NET Core Identity's <see cref="PasswordHasher{TUser}"/>: PBKDF2 with HMAC-SHA512, a
/// 128-bit random salt and <c>iterationCount</c> iterations, all recorded in the hash itself, compared in constant
/// time. A hash made with fewer iterations still verifies, and asks to be replaced.
/// </summary>
/// <remarks>
/// Also verifies the legacy hashes stored before: one HMAC-SHA512 of the password keyed by a 128-byte salt, fast
/// enough to brute-force, so a match always asks to be replaced. Version 1's <c>users/add</c> still stores them.
/// </remarks>
public sealed class Pbkdf2PasswordHasher(int iterationCount = Pbkdf2PasswordHasher.DefaultIterationCount) : IPasswordHasher
{
    /// <summary>OWASP's recommendation for PBKDF2-HMAC-SHA512 (Password Storage Cheat Sheet).</summary>
    public const int DefaultIterationCount = 210_000;

    private readonly PasswordHasher<User> _hasher = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = iterationCount
    }));

    public StoredPassword Hash(string password)
    {
        // The user is not part of the hash; PasswordHasher only takes it for subclasses that want it.
        return new StoredPassword(Convert.FromBase64String(_hasher.HashPassword(null!, password)), []);
    }

    public PasswordVerification Verify(StoredPassword stored, string password)
    {
        if (stored.Salt.Length > 0)
        {
            return VerifyLegacy(stored, password) ? PasswordVerification.SucceededRehashNeeded : PasswordVerification.Failed;
        }

        // Reports a payload it cannot read, e.g. a truncated one, as Failed rather than throwing.
        return _hasher.VerifyHashedPassword(null!, Convert.ToBase64String(stored.Hash), password) switch
        {
            PasswordVerificationResult.Success => PasswordVerification.Succeeded,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordVerification.SucceededRehashNeeded,
            _ => PasswordVerification.Failed
        };
    }

    private static bool VerifyLegacy(StoredPassword stored, string password)
    {
        var computed = HMACSHA512.HashData(stored.Salt, Encoding.UTF8.GetBytes(password));

        // False for a stored hash of another length, instead of reading past its end.
        return CryptographicOperations.FixedTimeEquals(computed, stored.Hash);
    }
}
