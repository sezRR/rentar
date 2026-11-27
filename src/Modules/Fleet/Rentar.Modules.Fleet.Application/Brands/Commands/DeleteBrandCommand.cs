using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Exceptions;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Fleet.Application.Brands.Commands;

/// <summary>Deletes the brand; throws <see cref="ConflictException"/> while a car still has it.</summary>
public sealed record DeleteBrandCommand(int Id);

public sealed class DeleteBrandCommandHandler(IBrandRepository brandRepository) : ICommandHandler<DeleteBrandCommand>
{
    public async Task HandleAsync(DeleteBrandCommand command, CancellationToken cancellationToken = default)
    {
        // The foreign key refuses it too; asking first turns that into an answer the caller can act on.
        if (await brandRepository.AnyAsync(b => b.Id == command.Id && b.Cars.Any(), cancellationToken))
        {
            throw new ConflictException(Messages.BrandHasCars);
        }

        await brandRepository.DeleteAsync(b => b.Id == command.Id, cancellationToken);
    }
}
