using Autofac.Features.Decorators;
using Rentar.Shared.Application.Transactions;
using Rentar.Shared.Application.UseCases;
using System.Threading;
using System.Threading.Tasks;
using System.Transactions;

namespace Rentar.Shared.Infrastructure.UseCases;

internal static class UseCaseTransaction
{
    public static IsolationLevel IsolationLevelOf(IDecoratorContext context)
    {
        return HandlerAttributes.Of<TransactionalAttribute>(context)[0].IsolationLevel;
    }

    public static TransactionScope Begin(IsolationLevel isolationLevel)
    {
        // Async flow carries the ambient transaction across the handler's awaits, which a default scope would lose.
        // Required joins a transaction the caller already runs in, e.g. an event handler's.
        return new TransactionScope(
            TransactionScopeOption.Required,
            new TransactionOptions { IsolationLevel = isolationLevel, Timeout = TransactionManager.DefaultTimeout },
            TransactionScopeAsyncFlowOption.Enabled);
    }
}

/// <summary>Runs the command handler it wraps in the transaction its <see cref="TransactionalAttribute"/> asks for.</summary>
public sealed class TransactionalCommandHandler<TCommand>(ICommandHandler<TCommand> inner, IDecoratorContext context)
    : ICommandHandler<TCommand>
{
    private readonly IsolationLevel _isolationLevel = UseCaseTransaction.IsolationLevelOf(context);

    public async Task HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        using var transaction = UseCaseTransaction.Begin(_isolationLevel);
        await inner.HandleAsync(command, cancellationToken);
        transaction.Complete();
    }
}

/// <summary>Runs the command handler it wraps in the transaction its <see cref="TransactionalAttribute"/> asks for.</summary>
public sealed class TransactionalCommandHandler<TCommand, TResult>(ICommandHandler<TCommand, TResult> inner, IDecoratorContext context)
    : ICommandHandler<TCommand, TResult>
{
    private readonly IsolationLevel _isolationLevel = UseCaseTransaction.IsolationLevelOf(context);

    public async Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
    {
        using var transaction = UseCaseTransaction.Begin(_isolationLevel);
        var result = await inner.HandleAsync(command, cancellationToken);
        transaction.Complete();
        return result;
    }
}
