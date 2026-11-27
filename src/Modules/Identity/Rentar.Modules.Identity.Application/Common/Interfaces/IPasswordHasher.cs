namespace Rentar.Modules.Identity.Application.Common.Interfaces;

/// <summary>
/// Turns a password into the hash and salt a user is stored with, and checks a password against them.
/// </summary>
public interface IPasswordHasher
{
    /// <summary>A new hash of <paramref name="password"/>, with a random salt of its own.</summary>
    StoredPassword Hash(string password);

    /// <summary>
    /// Whether <paramref name="password"/> is the one <paramref name="stored"/> was made from. Never throws for a
    /// malformed or truncated hash; it just does not match.
    /// </summary>
    PasswordVerification Verify(StoredPassword stored, string password);
}

/// <summary>What a user's password is stored as.</summary>
/// <remarks>
/// Current hashes carry their own salt, algorithm and work factor in <see cref="Hash"/>, and <see cref="Salt"/> is
/// empty. A non-empty <see cref="Salt"/> marks a legacy hash, kept only until its user next signs in.
/// </remarks>
public sealed record StoredPassword(byte[] Hash, byte[] Salt);

public enum PasswordVerification
{
    Failed,
    Succeeded,

    /// <summary>The password matches, but its hash is weaker than a new one would be; store a new one.</summary>
    SucceededRehashNeeded
}
