namespace Rentar.Shared.Application.Data;

/// <summary>
/// A module's transaction over its context for the current scope. Every command runs in one: the pipeline begins it,
/// saves and commits once the handler succeeds, and rolls it back otherwise, so what the handler changes through its
/// module's repositories and the events it publishes commit or roll back together. Work that must wait for the outcome,
/// e.g. deleting an image file, registers a callback here.
/// </summary>
/// <remarks>
/// <para>
/// Read committed. A check that a concurrent use case could make stale before the handler acts on it (the car's last
/// free image slot, the company's last owner) takes an advisory lock first, so the two run one after the other and the
/// second answers with the use case's own refusal. Under serializable PostgreSQL would abort one of them instead
/// (SQLSTATE 40001), and the client would get a 500.
/// </para>
/// <para>
/// One per module: a command changes only its own module's data, and another module hears of it through an event.
/// Reading another module through its API runs on that module's own connection, outside this transaction, which at
/// read committed sees what a read inside it would.
/// </para>
/// </remarks>
public interface IUnitOfWork
{
    /// <summary>Whether a transaction is open, begun here or joined from outside (e.g. by development seeding).</summary>
    bool HasActiveTransaction { get; }

    /// <summary>Begins a read committed transaction. Throws when one is open already: join it instead.</summary>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves what the context still tracks. Repositories save each write themselves, so this rarely has work.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Commits the transaction <see cref="BeginTransactionAsync"/> began, then runs the <see cref="OnCommitted"/>
    /// callbacks.
    /// </summary>
    Task CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Rolls back the transaction <see cref="BeginTransactionAsync"/> began, forgets what the context tracked, then runs
    /// the <see cref="OnRolledBack"/> callbacks. Does nothing when none is open. Never cancelled: it runs after a failure.
    /// </summary>
    Task RollbackAsync();

    /// <summary>
    /// Runs <paramref name="callback"/> once the open transaction has committed, after the ones registered before it.
    /// Throws when no transaction is open. A callback that throws is logged, and the next one still runs: the change
    /// has committed by then.
    /// </summary>
    void OnCommitted(Func<Task> callback);

    /// <summary>
    /// Runs <paramref name="callback"/> once the open transaction has rolled back, after the ones registered before it.
    /// Throws when no transaction is open. A callback that throws is logged, and the next one still runs.
    /// </summary>
    void OnRolledBack(Func<Task> callback);
}

/// <summary>Finds the unit of work of the module a use case belongs to.</summary>
public interface IUnitOfWorkResolver
{
    /// <summary>
    /// The unit of work of the module whose Application assembly declares <paramref name="useCase"/>, a command or query
    /// record, in the current scope. Throws for a type of no module with a database.
    /// </summary>
    IUnitOfWork For(Type useCase);
}
