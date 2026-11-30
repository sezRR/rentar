using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Rentar.Shared.Infrastructure.Messaging;

/// <summary>
/// Publishes the due messages of every module's outbox to the <see cref="IEventBus"/>. A message is marked processed
/// once the bus took it; a failed one waits twice as long before each retry, and after
/// <see cref="OutboxOptions.MaxAttempts"/> stays in the outbox with its error, for someone to look at.
/// </summary>
/// <remarks>
/// Each pass works in a scope of its own, over each module's context for that scope. Messages of one module go out in
/// the order they were published, but a failed message does not hold back the ones
/// after it. Should two processes deliver the same message, the subscribers' inboxes keep it from being handled twice.
/// </remarks>
public sealed partial class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    IntegrationEventSerializer serializer,
    IEventBus eventBus,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger)
{
    private const int MaxErrorLength = 4000;

    /// <summary>One pass over every outbox; answers how many messages it published.</summary>
    public async Task<int> ProcessAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var published = 0;

        await using var scope = scopeFactory.CreateAsyncScope();
        foreach (var store in scope.ServiceProvider.GetServices<IModuleMessageStore>())
        {
            var due = await store.GetDueAsync(timeProvider.GetUtcNow(), settings.BatchSize, settings.MaxAttempts, cancellationToken);

            foreach (var message in due)
            {
                try
                {
                    await eventBus.PublishAsync(message.Id, serializer.Deserialize(message.Type, message.Content), cancellationToken);
                    await store.MarkProcessedAsync(message.Id, timeProvider.GetUtcNow(), cancellationToken);
                    published++;
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    await RecordFailureAsync(store, message, exception, settings, cancellationToken);
                }
            }
        }

        return published;
    }

    private async Task RecordFailureAsync(
        IModuleMessageStore store,
        OutboxMessage message,
        Exception exception,
        OutboxOptions settings,
        CancellationToken cancellationToken)
    {
        var attempts = message.Attempts + 1;
        var delay = TimeSpan.FromSeconds(Math.Min(Math.Pow(2, attempts), settings.MaxRetryDelay.TotalSeconds));
        var error = exception.ToString();

        if (attempts >= settings.MaxAttempts)
        {
            LogGivingUp(exception, message.Type, message.Id, store.Schema, attempts);
        }
        else
        {
            LogRetrying(message.Type, message.Id, store.Schema, delay);
        }

        await store.RecordFailureAsync(
            message.Id,
            attempts,
            timeProvider.GetUtcNow() + delay,
            error.Length > MaxErrorLength ? error[..MaxErrorLength] : error,
            cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Giving up on {Type} {MessageId} in {Schema} after {Attempts} attempts")]
    private partial void LogGivingUp(Exception exception, string type, Guid messageId, string schema, int attempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Delivering {Type} {MessageId} in {Schema} failed; retrying in {Delay}")]
    private partial void LogRetrying(string type, Guid messageId, string schema, TimeSpan delay);
}
