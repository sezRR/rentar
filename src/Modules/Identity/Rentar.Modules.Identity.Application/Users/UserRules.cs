using FluentValidation;

namespace Rentar.Modules.Identity.Application.Users;

/// <summary>
/// What a valid user looks like, shared by every use case that takes one, so the caller hears about every field that
/// breaks it at once. <see cref="Domain.User"/>'s constructor enforces the name and email rules again, whoever builds
/// one; the password never reaches the domain, only its hash.
/// </summary>
internal static class UserRules
{
    extension<T>(IRuleBuilder<T, string> rule)
    {
        public IRuleBuilderOptions<T, string> ValidName()
        {
            return rule.NotEmpty();
        }

        public IRuleBuilderOptions<T, string> ValidEmail()
        {
            return rule.NotEmpty().EmailAddress();
        }

        public IRuleBuilderOptions<T, string> ValidPassword()
        {
            return rule.NotEmpty();
        }
    }
}
