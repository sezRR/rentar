using FluentValidation;
using Rentar.Modules.Fleet.Domain;

namespace Rentar.Modules.Fleet.Application.Cars;

/// <summary>
/// <see cref="Car"/>'s invariants, checked up front by every use case that takes a car, so the caller hears about
/// every field that breaks one at once. The car's constructor enforces them again, whoever builds it.
/// </summary>
internal static class CarRules
{
    extension<T>(IRuleBuilder<T, string> rule)
    {
        public IRuleBuilderOptions<T, string> ValidDescription()
        {
            return rule.NotEmpty().MinimumLength(Car.DescriptionMinLength);
        }
    }

    extension<T>(IRuleBuilder<T, int> rule)
    {
        public IRuleBuilderOptions<T, int> ValidModelYear()
        {
            return rule.GreaterThan(0);
        }
    }

    extension<T>(IRuleBuilder<T, decimal> rule)
    {
        public IRuleBuilderOptions<T, decimal> ValidDailyPrice()
        {
            return rule.GreaterThan(0);
        }
    }
}
