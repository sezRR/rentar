using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Shared.Application.Transactions;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Exceptions;
using System.Threading;
using System.Threading.Tasks;
using Rentar.Shared.Application.Caching;
using Rentar.Modules.Fleet.Application.Cars;

namespace Rentar.Modules.Fleet.Application.CarImages.Commands;

/// <summary>Deletes the image and its file; throws <see cref="NotFoundException"/> when there is no such image.</summary>
public sealed record DeleteCarImageCommand(int Id);

public sealed class DeleteCarImageCommandHandler(ICarImageRepository carImageRepository, IImageStorage imageStorage) : ICommandHandler<DeleteCarImageCommand>
{
    [InvalidatesCache(CarQueryCache.Tag)]
    [Transactional]
    public async Task HandleAsync(DeleteCarImageCommand command, CancellationToken cancellationToken = default)
    {
        var carImage = await carImageRepository.GetAsync(c => c.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException(Messages.CarImageNotFound);

        await carImageRepository.DeleteAsync(carImage, cancellationToken);
        imageStorage.Delete(carImage.ImagePath);
    }
}
