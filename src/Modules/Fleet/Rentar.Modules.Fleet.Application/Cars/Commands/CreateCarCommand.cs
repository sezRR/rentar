using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.Aspects.Caching;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Application.Validation;
using Rentar.Shared.Kernel.Exceptions;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Fleet.Application.Cars.Commands;

/// <summary>
/// Stores a new car and answers it with its id set. Throws <see cref="BusinessRuleException"/> when its brand or
/// color is not stored.
/// </summary>
public sealed record CreateCarCommand(
    int BrandId,
    int ColorId,
    int ModelYear,
    decimal DailyPrice,
    string Description,
    int MinimumFindeksRating);

public sealed class CreateCarCommandValidator : UseCaseValidator<CreateCarCommand>
{
    public CreateCarCommandValidator()
    {
        RuleFor(c => c.Description).ValidDescription();
        RuleFor(c => c.ModelYear).ValidModelYear();
        RuleFor(c => c.DailyPrice).ValidDailyPrice();
    }
}

public sealed class CreateCarCommandHandler(ICarRepository carRepository, IBrandRepository brandRepository, IColorRepository colorRepository) : ICommandHandler<CreateCarCommand, Car>
{
    [CacheRemoveAspect(CarQueryCache.Pattern, Priority = CarQueryCache.Priority)]
    public async Task<Car> HandleAsync(CreateCarCommand command, CancellationToken cancellationToken = default)
    {
        await CarReferences.EnsureExistAsync(brandRepository, colorRepository, command.BrandId, command.ColorId, cancellationToken);

        var car = new Car(
            command.BrandId,
            command.ColorId,
            command.ModelYear,
            command.DailyPrice,
            command.Description,
            command.MinimumFindeksRating);

        await carRepository.AddAsync(car, cancellationToken);
        return car;
    }
}
