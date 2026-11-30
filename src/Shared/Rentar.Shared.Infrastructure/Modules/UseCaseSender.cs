using Microsoft.Extensions.DependencyInjection;
using Rentar.Shared.Application.UseCases;
using System.Collections.Concurrent;
using System.Reflection;

namespace Rentar.Shared.Infrastructure.Modules;

/// <summary>
/// Runs a use case in the scope it is resolved from: the request's, an event subscriber's or development seeding's. It
/// resolves the record's handler and the behaviors registered under its kind there, so they share the scope's module
/// contexts and units of work, and runs the behaviors around the handler, the first registered outermost.
/// </summary>
/// <remarks>
/// The record's runtime type picks the handler. The first time a record type is sent, its kind is read from its marker
/// and a delegate closed over the record and result types is made and kept for the life of the process.
/// </remarks>
internal sealed class UseCaseSender(IServiceProvider services) : ISender
{
    private delegate Task<TResult> Send<TResult>(IServiceProvider services, IUseCase<TResult> useCase, CancellationToken cancellationToken);

    private static readonly ConcurrentDictionary<Type, Delegate> Senders = new();

    public Task<TResult> SendAsync<TResult>(IUseCase<TResult> useCase, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(useCase);
        var send = (Send<TResult>)Senders.GetOrAdd(useCase.GetType(), CreateSender);
        return send(services, useCase, cancellationToken);
    }

    public Task SendAsync(ICommand command, CancellationToken cancellationToken = default)
    {
        return SendAsync<Unit>(command, cancellationToken);
    }

    /// <summary>The <see cref="Send{TResult}"/> for a record type, closed over its kind's send method.</summary>
    private static Delegate CreateSender(Type useCase)
    {
        var (method, typeArguments, result) = useCase.GetInterfaces() switch
        {
            var kinds when kinds.Contains(typeof(ICommand)) =>
                (nameof(SendCommandAsync), [useCase], typeof(Unit)),
            var kinds when kinds.FirstOrDefault(IsKind(typeof(ICommand<>))) is { } command =>
                (nameof(SendCommandWithResultAsync), [useCase, command.GetGenericArguments()[0]], command.GetGenericArguments()[0]),
            var kinds when kinds.FirstOrDefault(IsKind(typeof(IQuery<>))) is { } query =>
                (nameof(SendQueryAsync), new[] { useCase, query.GetGenericArguments()[0] }, query.GetGenericArguments()[0]),
            _ => throw new InvalidOperationException($"{useCase.FullName} is neither a command nor a query, so no handler runs it.")
        };

        return typeof(UseCaseSender)
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(typeArguments)
            .CreateDelegate(typeof(Send<>).MakeGenericType(result));
    }

    private static Func<Type, bool> IsKind(Type kind)
    {
        return type => type.IsGenericType && type.GetGenericTypeDefinition() == kind;
    }

    private static Task<Unit> SendCommandAsync<TCommand>(IServiceProvider services, IUseCase<Unit> useCase, CancellationToken cancellationToken)
        where TCommand : ICommand
    {
        var command = (TCommand)useCase;
        var handler = services.GetRequiredService<ICommandHandler<TCommand>>();
        return RunAsync(services, UseCaseKind.Command, command, async token =>
        {
            await handler.HandleAsync(command, token);
            return Unit.Value;
        }, cancellationToken);
    }

    private static Task<TResult> SendCommandWithResultAsync<TCommand, TResult>(IServiceProvider services, IUseCase<TResult> useCase, CancellationToken cancellationToken)
        where TCommand : ICommand<TResult>
    {
        var command = (TCommand)useCase;
        var handler = services.GetRequiredService<ICommandHandler<TCommand, TResult>>();
        return RunAsync(services, UseCaseKind.Command, command, token => handler.HandleAsync(command, token), cancellationToken);
    }

    private static Task<TResult> SendQueryAsync<TQuery, TResult>(IServiceProvider services, IUseCase<TResult> useCase, CancellationToken cancellationToken)
        where TQuery : IQuery<TResult>
    {
        var query = (TQuery)useCase;
        var handler = services.GetRequiredService<IQueryHandler<TQuery, TResult>>();
        return RunAsync(services, UseCaseKind.Query, query, token => handler.HandleAsync(query, token), cancellationToken);
    }

    /// <summary>
    /// Wraps <paramref name="handle"/> in the behaviors registered for <paramref name="kind"/> that apply to
    /// <typeparamref name="TUseCase"/>, the first registered outermost, and runs them.
    /// </summary>
    private static Task<TResult> RunAsync<TUseCase, TResult>(
        IServiceProvider services,
        UseCaseKind kind,
        TUseCase useCase,
        UseCaseHandlerDelegate<TResult> handle,
        CancellationToken cancellationToken)
    {
        var behaviors = services.GetKeyedServices<IUseCaseBehavior<TUseCase, TResult>>(kind).ToArray();
        var next = handle;

        for (var i = behaviors.Length - 1; i >= 0; i--)
        {
            var (behavior, inner) = (behaviors[i], next);
            next = token => behavior.HandleAsync(useCase, inner, token);
        }

        return next(cancellationToken);
    }
}
