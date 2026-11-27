using Microsoft.EntityFrameworkCore;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Infrastructure.Persistence;
using System.Reflection;

namespace Rentar.Shared.Infrastructure.Messaging;

internal sealed class ModuleMessageStore<TContext>(
    TContext context,
    ModuleUnitOfWork<TContext> unitOfWork,
    Assembly contractsAssembly,
    Assembly applicationAssembly) : IModuleMessageStore where TContext : DbContext
{
    public string Schema => context.Model.GetDefaultSchema()
        ?? throw new InvalidOperationException($"{typeof(TContext).Name} has no default schema; every module context sets one.");

    public Assembly ContractsAssembly { get; } = contractsAssembly;

    public Assembly ApplicationAssembly { get; } = applicationAssembly;

    public IUnitOfWork UnitOfWork { get; } = unitOfWork;

    public Task AddToOutboxAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        context.Set<OutboxMessage>().Add(message);
        return SaveAsync(cancellationToken);
    }

    public async Task<List<OutboxMessage>> GetDueAsync(DateTimeOffset now, int batchSize, int maxAttempts, CancellationToken cancellationToken = default)
    {
        return await context.Set<OutboxMessage>()
            .Where(m => m.ProcessedOn == null && m.Attempts < maxAttempts && m.NextAttemptOn <= now)
            .OrderBy(m => m.OccurredOn)
            .ThenBy(m => m.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public async Task MarkProcessedAsync(Guid messageId, DateTimeOffset processedOn, CancellationToken cancellationToken = default)
    {
        await context.Set<OutboxMessage>()
            .Where(m => m.Id == messageId)
            .ExecuteUpdateAsync(message => message
                .SetProperty(m => m.ProcessedOn, processedOn)
                .SetProperty(m => m.Error, (string?)null), cancellationToken);
    }

    public async Task RecordFailureAsync(
        Guid messageId,
        int attempts,
        DateTimeOffset nextAttemptOn,
        string error,
        CancellationToken cancellationToken = default)
    {
        await context.Set<OutboxMessage>()
            .Where(m => m.Id == messageId)
            .ExecuteUpdateAsync(message => message
                .SetProperty(m => m.Attempts, attempts)
                .SetProperty(m => m.NextAttemptOn, nextAttemptOn)
                .SetProperty(m => m.Error, error), cancellationToken);
    }

    public async Task<bool> HasHandledAsync(Guid messageId, string handler, CancellationToken cancellationToken = default)
    {
        return await context.Set<InboxMessage>().AnyAsync(m => m.MessageId == messageId && m.Handler == handler, cancellationToken);
    }

    public async Task MarkHandledAsync(Guid messageId, string handler, DateTimeOffset processedOn, CancellationToken cancellationToken = default)
    {
        context.Set<InboxMessage>().Add(new InboxMessage { MessageId = messageId, Handler = handler, ProcessedOn = processedOn });
        await SaveAsync(cancellationToken);
    }

    /// <summary>Saves at once, like the module's repositories, and forgets what the context tracked either way.</summary>
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            context.ChangeTracker.Clear();
        }
    }
}
