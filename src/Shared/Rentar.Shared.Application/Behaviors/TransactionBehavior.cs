using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Shared.Application.Behaviors;

/// <summary>
/// Runs the rest of the pipeline in the command module's transaction; see <see cref="IUnitOfWork"/>. A transaction
/// already open, e.g. the event dispatcher's, is joined and left for its owner to end; otherwise one is begun,
/// committed once the handler and the final save succeed, and rolled back if either fails. Runs for every command,
/// closest to the handler.
/// </summary>
public sealed class TransactionBehavior<TCommand, TResult>(IUnitOfWorkResolver unitOfWorks) : IUseCaseBehavior<TCommand, TResult>
{
    public async Task<TResult> HandleAsync(TCommand command, UseCaseHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        var unitOfWork = unitOfWorks.For(typeof(TCommand));

        if (unitOfWork.HasActiveTransaction)
        {
            var joined = await next(cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return joined;
        }

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await next(cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }
}
