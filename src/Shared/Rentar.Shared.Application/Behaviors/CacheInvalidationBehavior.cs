using Microsoft.Extensions.Caching.Hybrid;
using Rentar.Shared.Application.Caching;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Shared.Application.Behaviors;

/// <summary>
/// Once the rest of the pipeline has succeeded, drops the cache tags the command's <see cref="IInvalidatesCache"/>
/// names. Runs for commands that implement <see cref="IInvalidatesCache"/>, between validation and the transaction.
/// </summary>
public sealed class CacheInvalidationBehavior<TCommand, TResult>(HybridCache cache, IUnitOfWorkResolver unitOfWorks)
    : IUseCaseBehavior<TCommand, TResult>
    where TCommand : IInvalidatesCache
{
    private static readonly string[] Tags = TCommand.CacheTags.Distinct().ToArray();

    /// <remarks>
    /// Drops the tags' entries now and, when the command ran inside a transaction it did not open itself, e.g. the
    /// event dispatcher's, again once that commits: until then a read could still cache the values the command
    /// replaced. A command's own transaction has already committed here, since its behavior sits inside this one. Never
    /// cancelled: the change is made, and a request cancelled now must not leave its old values cached.
    /// </remarks>
    public async Task<TResult> HandleAsync(TCommand command, UseCaseHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        var result = await next(cancellationToken);

        var unitOfWork = unitOfWorks.For(typeof(TCommand));
        if (unitOfWork.HasActiveTransaction)
        {
            unitOfWork.OnCommitted(() => cache.RemoveByTagAsync(Tags, CancellationToken.None).AsTask());
        }

        await cache.RemoveByTagAsync(Tags, CancellationToken.None);
        return result;
    }
}
