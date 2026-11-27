using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Shared.Application.Behaviors;

internal static class UseCaseTransaction
{
    /// <summary>
    /// Runs <paramref name="handle"/> in the command module's transaction: a transaction already open, e.g. the event
    /// dispatcher's, is joined and left for its owner to end; otherwise one is begun, committed once the handler and the
    /// final save succeed, and rolled back if either fails.
    /// </summary>
    public static async Task<TResult> RunAsync<TResult>(IUnitOfWork unitOfWork, Func<Task<TResult>> handle, CancellationToken cancellationToken)
    {
        if (unitOfWork.HasActiveTransaction)
        {
            var joined = await handle();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return joined;
        }

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await handle();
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

/// <summary>
/// Runs the command handler it wraps in its module's transaction; see <see cref="IUnitOfWork"/>. Wraps every command,
/// closest to the handler.
/// </summary>
public sealed class CommandTransactionBehavior<TCommand>(ICommandHandler<TCommand> inner, IUnitOfWorkResolver unitOfWorks)
    : ICommandHandler<TCommand>
{
    public Task HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        return UseCaseTransaction.RunAsync(unitOfWorks.For(typeof(TCommand)), async () =>
        {
            await inner.HandleAsync(command, cancellationToken);
            return true;
        }, cancellationToken);
    }
}

/// <summary>
/// Runs the command handler it wraps in its module's transaction; see <see cref="IUnitOfWork"/>. Wraps every command,
/// closest to the handler.
/// </summary>
public sealed class CommandTransactionBehavior<TCommand, TResult>(ICommandHandler<TCommand, TResult> inner, IUnitOfWorkResolver unitOfWorks)
    : ICommandHandler<TCommand, TResult>
{
    public Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        return UseCaseTransaction.RunAsync(unitOfWorks.For(typeof(TCommand)), () => inner.HandleAsync(command, cancellationToken), cancellationToken);
    }
}
