using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Rentar.Shared.Application.Data;
using System.Data;
using System.Data.Common;

namespace Rentar.Shared.Infrastructure.Persistence;

/// <summary>What only infrastructure does with a module's unit of work: lend it a transaction opened elsewhere.</summary>
internal interface IModuleUnitOfWork
{
    /// <summary>
    /// Runs the module's context on <paramref name="connection"/> inside <paramref name="transaction"/>, which the
    /// caller opened and ends, e.g. one development seeding run across every module. Call it before the context
    /// connects. Use cases then join the transaction instead of beginning their own.
    /// </summary>
    Task UseExternalTransactionAsync(DbConnection connection, DbTransaction transaction, CancellationToken cancellationToken = default);

    /// <summary>Lets go of the transaction lent by <see cref="UseExternalTransactionAsync"/> once the caller has ended it.</summary>
    Task EndExternalTransactionAsync(bool committed);
}

/// <summary>
/// The <see cref="IUnitOfWork"/> of the module that owns <typeparamref name="TContext"/>, over the context of the
/// current scope, which the module's repositories and message store share. Its transaction is that context's.
/// </summary>
/// <remarks>
/// A scope that ends while a transaction begun here is still open, e.g. a cancelled request, rolls it back and runs the
/// rolled-back callbacks.
/// </remarks>
public sealed class ModuleUnitOfWork<TContext>(TContext context, ILogger<ModuleUnitOfWork<TContext>> logger)
    : IUnitOfWork, IModuleUnitOfWork, IAsyncDisposable, IDisposable
    where TContext : DbContext
{
    private readonly List<Func<Task>> _committed = [];
    private readonly List<Func<Task>> _rolledBack = [];

    /// <summary>The transaction begun here, which only this unit of work commits or rolls back.</summary>
    private IDbContextTransaction? _transaction;

    public bool HasActiveTransaction => context.Database.CurrentTransaction is not null;

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (HasActiveTransaction)
        {
            throw new InvalidOperationException($"{typeof(TContext).Name} already runs in a transaction; join it instead.");
        }

        _transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return context.SaveChangesAsync(cancellationToken);
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        var transaction = _transaction
            ?? throw new InvalidOperationException($"No transaction begun by this unit of work of {typeof(TContext).Name} to commit.");

        await transaction.CommitAsync(cancellationToken);
        await EndAsync(transaction, committed: true);
    }

    public async Task RollbackAsync()
    {
        if (_transaction is not { } transaction)
        {
            return;
        }

        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        finally
        {
            await EndAsync(transaction, committed: false);
        }
    }

    public void OnCommitted(Func<Task> callback)
    {
        RequireTransaction();
        _committed.Add(callback);
    }

    public void OnRolledBack(Func<Task> callback)
    {
        RequireTransaction();
        _rolledBack.Add(callback);
    }

    public async Task UseExternalTransactionAsync(DbConnection connection, DbTransaction transaction, CancellationToken cancellationToken = default)
    {
        context.Database.SetDbConnection(connection);
        await context.Database.UseTransactionAsync(transaction, cancellationToken);
    }

    public async Task EndExternalTransactionAsync(bool committed)
    {
        await context.Database.UseTransactionAsync(null);
        await RunCallbacksAsync(committed);
    }

    public async ValueTask DisposeAsync()
    {
        await RollbackAsync();
    }

    public void Dispose()
    {
        RollbackAsync().GetAwaiter().GetResult();
    }

    private void RequireTransaction()
    {
        if (!HasActiveTransaction)
        {
            throw new InvalidOperationException($"{typeof(TContext).Name} runs in no transaction; only a command runs in one.");
        }
    }

    private async Task EndAsync(IDbContextTransaction transaction, bool committed)
    {
        _transaction = null;
        await transaction.DisposeAsync();

        if (!committed)
        {
            // Nothing tracked stays behind to be saved by a later use case in the same scope.
            context.ChangeTracker.Clear();
        }

        await RunCallbacksAsync(committed);
    }

    private async Task RunCallbacksAsync(bool committed)
    {
        var callbacks = (committed ? _committed : _rolledBack).ToList();
        _committed.Clear();
        _rolledBack.Clear();

        foreach (var callback in callbacks)
        {
            try
            {
                await callback();
            }
            catch (Exception exception)
            {
                UnitOfWorkLog.CallbackFailed(logger, exception, typeof(TContext).Name, committed ? "commit" : "rollback");
            }
        }
    }
}

internal static partial class UnitOfWorkLog
{
    [LoggerMessage(Level = LogLevel.Error, Message = "A callback of {Context} after {Outcome} failed")]
    public static partial void CallbackFailed(ILogger logger, Exception exception, string context, string outcome);
}
