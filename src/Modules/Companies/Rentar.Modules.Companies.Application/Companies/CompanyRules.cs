using FluentValidation;

namespace Rentar.Modules.Companies.Application.Companies;

/// <summary>
/// What a valid company looks like, shared by every use case that takes one, so the caller hears about every field
/// that breaks it at once. <see cref="Domain.Company"/> enforces it again, however it is built or renamed.
/// </summary>
internal static class CompanyRules
{
    extension<T>(IRuleBuilder<T, string> rule)
    {
        public IRuleBuilderOptions<T, string> ValidCompanyName()
        {
            return rule.NotEmpty();
        }
    }
}
