using Rentar.Shared.Kernel.Entities;
using Rentar.Shared.Kernel.Exceptions;

namespace Rentar.Modules.Identity.Domain;

/// <summary>
/// A user account. It is only built with a first and last name and an email address; the constructor refuses
/// others with <see cref="BusinessRuleException"/>.
/// </summary>
public class User : IEntity
{
#pragma warning disable CS8618 // EF Core sets every stored value itself, after this runs.
    /// <summary>For EF Core, which sets the stored values itself when it reads a user.</summary>
    private User()
    {
    }
#pragma warning restore CS8618

    public User(string firstName, string lastName, string email, byte[] passwordHash, byte[] passwordSalt, bool status)
    {
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
        {
            throw new BusinessRuleException(DomainMessages.UserNameMissing);
        }

        if (!IsEmailAddress(email))
        {
            throw new BusinessRuleException(DomainMessages.UserEmailInvalid);
        }

        FirstName = firstName;
        LastName = lastName;
        Email = email;
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        Status = status;
    }

    public int Id { get; private init; }
    public string FirstName { get; private init; }
    public string LastName { get; private init; }

    /// <summary>Unique: no two users share an email.</summary>
    public string Email { get; private init; }

    /// <summary>
    /// The password's hash. Current hashes carry their own salt and leave <see cref="PasswordSalt"/> empty; a
    /// non-empty salt marks a legacy hash, replaced when the user next signs in.
    /// </summary>
    public byte[] PasswordHash { get; private init; }

    public byte[] PasswordSalt { get; private init; }

    /// <summary>Whether the user is active, so they can sign in.</summary>
    public bool Status { get; private init; }

    /// <summary>The operation claims granted to the user, linked through <see cref="UserOperationClaim"/>.</summary>
    public ICollection<OperationClaim> OperationClaims { get; private init; } = [];

    /// <summary>The same user with new details and password; whether they are active stays as it is.</summary>
    public User WithDetails(string firstName, string lastName, string email, byte[] passwordHash, byte[] passwordSalt)
    {
        return new User(firstName, lastName, email, passwordHash, passwordSalt, Status) { Id = Id };
    }

    /// <summary>The same user, inactive, so they can no longer sign in.</summary>
    public User Deactivated()
    {
        // Copied as stored rather than rebuilt: only the status changes, so nothing else is checked again.
        return new User
        {
            Id = Id,
            FirstName = FirstName,
            LastName = LastName,
            Email = Email,
            PasswordHash = PasswordHash,
            PasswordSalt = PasswordSalt,
            Status = false
        };
    }

    /// <summary>The same user with the same password stored another way, e.g. hashed again with a stronger algorithm.</summary>
    public User WithPasswordHash(byte[] passwordHash, byte[] passwordSalt)
    {
        // Copied as stored, like Deactivated: only how the password is stored changes.
        return new User
        {
            Id = Id,
            FirstName = FirstName,
            LastName = LastName,
            Email = Email,
            PasswordHash = passwordHash,
            PasswordSalt = passwordSalt,
            Status = Status
        };
    }

    /// <summary>
    /// One <c>@</c>, neither first nor last: the check FluentValidation's <c>EmailAddress()</c> makes, so the domain
    /// and the use cases' validators agree on what an address is.
    /// </summary>
    private static bool IsEmailAddress(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var at = email.IndexOf('@');
        return at > 0 && at != email.Length - 1 && at == email.LastIndexOf('@');
    }
}
