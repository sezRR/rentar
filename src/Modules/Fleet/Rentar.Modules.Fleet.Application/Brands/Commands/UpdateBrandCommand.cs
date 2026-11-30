using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Application.Validation;
using Rentar.Shared.Application.Caching;
using Rentar.Modules.Fleet.Application.Cars;

namespace Rentar.Modules.Fleet.Application.Brands.Commands;

public sealed record UpdateBrandCommand(int Id, string BrandName) : ICommand, IInvalidatesCache
{
    public static IReadOnlyList<string> CacheTags { get; } = [CarQueryCache.Tag];
}

public sealed class UpdateBrandCommandValidator : UseCaseValidator<UpdateBrandCommand>
{
    public UpdateBrandCommandValidator()
    {
        RuleFor(b => b.BrandName).ValidBrandName();
    }
}

public sealed class UpdateBrandCommandHandler(IBrandRepository brandRepository) : ICommandHandler<UpdateBrandCommand>
{
    public Task HandleAsync(UpdateBrandCommand command, CancellationToken cancellationToken = default)
    {
        return brandRepository.UpdateAsync(new Brand(command.BrandName) { Id = command.Id }, cancellationToken);
    }
}
