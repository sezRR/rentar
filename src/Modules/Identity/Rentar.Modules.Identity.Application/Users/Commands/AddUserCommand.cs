using Rentar.Modules.Identity.Application.Common.Interfaces;
using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Application.Validation;
using Rentar.Shared.Kernel.Exceptions;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Identity.Application.Users.Commands;

/// <summary>
/// Stores a user exactly as given, hash and salt included; throws <see cref="ConflictException"/> when the email is
/// already registered. Accounts with a password are created by <see cref="Auth.Commands.RegisterUserCommand"/>.
/// </summary>
/// <remarks>
/// Version 1 clients make the hash themselves, the legacy way (see <see cref="Common.Interfaces.IPasswordHasher"/>), so the
/// user signs in with it once, and that sign-in stores a current hash instead.
/// </remarks>
public sealed record AddUserCommand(
    string FirstName,
    string LastName,
    string Email,
    byte[] PasswordHash,
    byte[] PasswordSalt,
    bool Status);

public sealed class AddUserCommandValidator : UseCaseValidator<AddUserCommand>
{
    public AddUserCommandValidator()
    {
        RuleFor(u => u.FirstName).ValidName();
        RuleFor(u => u.LastName).ValidName();
        RuleFor(u => u.Email).ValidEmail();
    }
}

public sealed class AddUserCommandHandler(IUserRepository userRepository) : ICommandHandler<AddUserCommand>
{
    public async Task HandleAsync(AddUserCommand command, CancellationToken cancellationToken = default)
    {
        // The unique index refuses it too; asking first turns that into an answer the caller can act on.
        if (await userRepository.AnyAsync(u => u.Email == command.Email, cancellationToken))
        {
            throw new ConflictException(Messages.UserAlreadyExists);
        }

        var user = new User(
            command.FirstName, command.LastName, command.Email, command.PasswordHash, command.PasswordSalt, command.Status);

        await userRepository.AddAsync(user, cancellationToken);
    }
}
