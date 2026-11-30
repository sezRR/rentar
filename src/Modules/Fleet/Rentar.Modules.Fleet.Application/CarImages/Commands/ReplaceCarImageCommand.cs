using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Exceptions;
using Rentar.Shared.Application.Caching;
using Rentar.Modules.Fleet.Application.Cars;

namespace Rentar.Modules.Fleet.Application.CarImages.Commands;

/// <summary>
/// Replaces the stored file of image <see cref="Id"/> with <see cref="File"/>; the image stays with its car. Throws
/// <see cref="BusinessRuleException"/> when the file is missing or not a PNG or JPEG, and
/// <see cref="NotFoundException"/> when there is no such image.
/// </summary>
public sealed record ReplaceCarImageCommand(int Id, FileUpload? File) : ICommand, IInvalidatesCache
{
    public static IReadOnlyList<string> CacheTags { get; } = [CarQueryCache.Tag];
}

public sealed class ReplaceCarImageCommandHandler(ICarImageRepository carImageRepository, IImageStorage imageStorage, TimeProvider timeProvider)
    : ICommandHandler<ReplaceCarImageCommand>
{
    public async Task HandleAsync(ReplaceCarImageCommand command, CancellationToken cancellationToken = default)
    {
        if (command.File is not { } file || !await ImageFileValidator.IsSupportedImageAsync(file, cancellationToken))
        {
            throw new BusinessRuleException(Messages.CarImageInvalidFile);
        }

        // The stored path is used, not one sent by the client, so only this image's file is replaced.
        var existing = await carImageRepository.GetAsync(c => c.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException(Messages.CarImageNotFound);

        var imagePath = await imageStorage.ReplaceAsync(file, existing.ImagePath, cancellationToken);

        await carImageRepository.UpdateAsync(existing.WithFile(imagePath, timeProvider.GetUtcNow()), cancellationToken);
    }
}
