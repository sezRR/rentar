using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Rentar.Modules.Fleet.Application.CarImages;
using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Infrastructure.Persistence;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Fleet.Infrastructure.Storage;

/// <summary>
/// Keeps uploaded images in the configured uploads folder on local disk. The files follow the transaction of Fleet's
/// unit of work: a file stored for a change that rolls back is deleted, and a file is deleted only once the change that
/// drops it has committed.
/// </summary>
public class LocalImageStorage(
    IOptions<ImageStorageOptions> options,
    IHostEnvironment environment,
    ModuleUnitOfWork<FleetDbContext> unitOfWork) : IImageStorage
{
    private readonly IUnitOfWork _unitOfWork = unitOfWork;

    public string UploadsPath { get; } = Path.GetFullPath(options.Value.DefaultCarImagePath, environment.ContentRootPath);

    public async Task<string> SaveAsync(FileUpload file, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(UploadsPath);

        var fileName = NewFileName(file);
        var fullPath = Path.Combine(UploadsPath, fileName);

        var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true);
        try
        {
            await using (target)
            await using (var source = file.OpenReadStream())
            {
                await source.CopyToAsync(target, cancellationToken);
            }
        }
        catch
        {
            // A copy cut short, e.g. by a cancelled request, leaves no partial file behind.
            File.Delete(fullPath);
            throw;
        }

        if (_unitOfWork.HasActiveTransaction)
        {
            _unitOfWork.OnRolledBack(() =>
            {
                File.Delete(fullPath);
                return Task.CompletedTask;
            });
        }

        return fileName;
    }

    public async Task<string> ReplaceAsync(FileUpload file, string oldFileName, CancellationToken cancellationToken = default)
    {
        var fileName = await SaveAsync(file, cancellationToken);

        Delete(oldFileName);

        return fileName;
    }

    public void Delete(string fileName)
    {
        // The default image is shared by every car without an upload, so it is never removed.
        if (string.IsNullOrEmpty(fileName) || fileName == IImageStorage.DefaultImageName)
        {
            return;
        }

        // Only the file name is kept so a stored value can not point outside the uploads folder.
        var fullPath = Path.Combine(UploadsPath, Path.GetFileName(fileName));

        if (!_unitOfWork.HasActiveTransaction)
        {
            File.Delete(fullPath);
            return;
        }

        _unitOfWork.OnCommitted(() =>
        {
            File.Delete(fullPath);
            return Task.CompletedTask;
        });
    }

    private static string NewFileName(FileUpload file)
    {
        return Guid.NewGuid().ToString("N") + Path.GetExtension(file.FileName).ToLowerInvariant();
    }
}
