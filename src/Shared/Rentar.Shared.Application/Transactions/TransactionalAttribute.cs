using System;
using System.Transactions;

namespace Rentar.Shared.Application.Transactions;

/// <summary>
/// Runs a command handler in an ambient transaction that commits only when its task succeeds, so what it changes
/// through any repository, the events it publishes and the image files it stores or deletes commit or roll back together.
/// Put it on the handler's <c>HandleAsync</c>; a handler decorator applies it.
/// </summary>
/// <remarks>
/// The repositories open one short-lived context after another, and Npgsql hands each the transaction's connection,
/// so the transaction stays local. Two connections open at once would need a distributed transaction, which fails.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class TransactionalAttribute(IsolationLevel isolationLevel = IsolationLevel.Serializable) : Attribute
{
    public IsolationLevel IsolationLevel { get; } = isolationLevel;
}
