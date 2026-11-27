using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Kernel.Events;
using System.Collections.Concurrent;
using System.Reflection;

namespace Rentar.Shared.Infrastructure.Messaging;

/// <summary>
/// Runs every module's handler of an event once per message. Each handler runs in a scope of its own, in a transaction
/// of its module's unit of work together with the inbox entry that records it, so a handler that fails leaves nothing
/// behind and is tried again with the next delivery, while the ones that succeeded are skipped then. The use case the
/// handler runs joins that transaction.
/// </summary>
public sealed partial class IntegrationEventDispatcher(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<IntegrationEventDispatcher> logger)
{
    private static readonly MethodInfo HandleMethod =
        typeof(IntegrationEventDispatcher).GetMethod(nameof(HandleAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly ConcurrentDictionary<Type, Func<object, IIntegrationEvent, CancellationToken, Task>> Handlers = new();

    /// <summary>The handler types of each event type, found once; each is resolved anew for every message.</summary>
    private readonly ConcurrentDictionary<Type, IReadOnlyList<Type>> _subscribers = new();

    /// <summary>Throws, once every handler has had its turn, when any of them failed.</summary>
    public async Task DispatchAsync(Guid messageId, IIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var eventType = integrationEvent.GetType();
        var handle = Handlers.GetOrAdd(eventType, type => HandleMethod.MakeGenericMethod(type)
            .CreateDelegate<Func<object, IIntegrationEvent, CancellationToken, Task>>());
        var failures = new List<Exception>();

        foreach (var handlerType in SubscribersOf(eventType))
        {
            var handlerName = handlerType.FullName!;

            // A scope of its own, so what a failed handler leaves in its module's context goes with it.
            await using var scope = scopeFactory.CreateAsyncScope();
            var inbox = scope.ServiceProvider.GetKeyedService<IModuleMessageStore>(handlerType.Assembly)
                ?? throw new InvalidOperationException($"{handlerName} belongs to no module with messaging.");
            var unitOfWork = inbox.UnitOfWork;

            try
            {
                await unitOfWork.BeginTransactionAsync(cancellationToken);
                try
                {
                    if (!await inbox.HasHandledAsync(messageId, handlerName, cancellationToken))
                    {
                        await handle(scope.ServiceProvider.GetRequiredService(handlerType), integrationEvent, cancellationToken);
                        await inbox.MarkHandledAsync(messageId, handlerName, timeProvider.GetUtcNow(), cancellationToken);
                    }

                    await unitOfWork.SaveChangesAsync(cancellationToken);
                    await unitOfWork.CommitAsync(cancellationToken);
                }
                catch
                {
                    await unitOfWork.RollbackAsync();
                    throw;
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                LogHandlerFailed(exception, handlerName, eventType.Name, messageId);
                failures.Add(exception);
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException($"{failures.Count} handler(s) of {eventType.Name} {messageId} failed.", failures);
        }
    }

    private IReadOnlyList<Type> SubscribersOf(Type eventType)
    {
        return _subscribers.GetOrAdd(eventType, type =>
        {
            using var scope = scopeFactory.CreateScope();
            return scope.ServiceProvider.GetServices(typeof(IIntegrationEventHandler<>).MakeGenericType(type))
                .Select(handler => handler!.GetType())
                .ToList();
        });
    }

    private static Task HandleAsync<TEvent>(object handler, IIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        return ((IIntegrationEventHandler<TEvent>)handler).HandleAsync((TEvent)integrationEvent, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Handler} failed to handle {Event} {MessageId}")]
    private partial void LogHandlerFailed(Exception exception, string handler, string @event, Guid messageId);
}
