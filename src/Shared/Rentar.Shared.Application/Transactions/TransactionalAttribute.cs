using System;
using System.Transactions;

namespace Rentar.Shared.Application.Transactions;

/// <summary>
/// Runs a command handler in an ambient transaction that commits only when its task succeeds, so what it changes
/// through any repository, the events it publishes and the image files it stores or deletes commit or roll back together.
/// Put it on the handler's <c>HandleAsync</c>; a handler decorator applies it.
/// </summary>
/// <remarks>
/// <para>
/// Read committed unless the handler asks for more. A check that a concurrent use case could make stale before the
/// handler acts on it (the car's last free image slot, the company's last owner) takes an advisory lock first, so the
/// two run one after the other and the second answers with the use case's own refusal. Under serializable PostgreSQL
/// aborts one of them instead (SQLSTATE 40001), which nothing retries, so the client would get a 500.
/// </para>
/// <para>
/// The repositories open one short-lived context after another, and Npgsql hands each the transaction's connection,
/// so the transaction stays local. Two connections open at once would need a distributed transaction, which fails.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class TransactionalAttribute(IsolationLevel isolationLevel = TransactionalAttribute.DefaultIsolationLevel) : Attribute
{
    /// <summary>
    /// Also the level of every other transaction a use case may run in, e.g. the one an event handler runs in: a use
    /// case joins it, and a transaction can not be joined at another level.
    /// </summary>
    public const IsolationLevel DefaultIsolationLevel = IsolationLevel.ReadCommitted;

    public IsolationLevel IsolationLevel { get; } = isolationLevel;
}
