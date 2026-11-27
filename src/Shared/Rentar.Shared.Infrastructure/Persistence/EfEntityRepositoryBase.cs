using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Kernel.Entities;
using Rentar.Shared.Kernel.Exceptions;
using Rentar.Shared.Kernel.Paging;
using System.Linq.Expressions;

namespace Rentar.Shared.Infrastructure.Persistence;

/// <summary>
/// Works on the module's context for the current scope, which every repository, the message store and the unit of
/// work of that module share, so a use case's writes all run on the connection that holds its transaction.
/// </summary>
/// <remarks>
/// <para>
/// Each write saves at once (write-through): a database-generated id is set when the write returns, and a later read
/// sees it. The use case's transaction makes its writes commit or roll back together.
/// </para>
/// <para>
/// Entities are built once and never edited, so a write states what happens to exactly the entity it is given: its
/// navigations are left alone, and an update or delete of an entity that is not stored fails rather than inserting it.
/// After each write the context forgets every entity it tracked, as if the write had run on a context of its own, so a
/// later write of another instance with the same key does not collide with it, and a write that failed is not saved again.
/// </para>
/// </remarks>
public abstract class EfEntityRepositoryBase<TEntity, TContext>(TContext context) : IEntityRepository<TEntity>
    where TEntity : class, IEntity
    where TContext : DbContext
{
    private static PageKey<TEntity>? _pageKey;

    protected TContext Context { get; } = context;

    public Task<List<TEntity>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return Context.Set<TEntity>().ToListAsync(cancellationToken);
    }

    public Task<List<TEntity>> GetAllAsync(Expression<Func<TEntity, bool>> filter, CancellationToken cancellationToken = default)
    {
        return Context.Set<TEntity>().Where(filter).ToListAsync(cancellationToken);
    }

    public Task<Page<TEntity>> GetPageAsync(PageRequest? page, CancellationToken cancellationToken = default)
    {
        return GetPageAsync(_ => true, page, cancellationToken);
    }

    public Task<Page<TEntity>> GetPageAsync(Expression<Func<TEntity, bool>> filter, PageRequest? page, CancellationToken cancellationToken = default)
    {
        return Context.Set<TEntity>().Where(filter).ToPageAsync(PageKeyOf(Context), page, cancellationToken);
    }

    /// <summary>
    /// Pages by the entity's primary key, read from the model once. Only a single <c>int</c> key can be continued
    /// after, which every paged entity has.
    /// </summary>
    private static PageKey<TEntity> PageKeyOf(DbContext context)
    {
        return _pageKey ??= Build();

        PageKey<TEntity> Build()
        {
            var key = context.Model.FindEntityType(typeof(TEntity))?.FindPrimaryKey();
            if (key?.Properties is not [{ ClrType: var type, PropertyInfo: { } property }] || type != typeof(int))
            {
                throw new NotSupportedException($"{typeof(TEntity).Name} can only be paged by a single int key.");
            }

            var entity = Expression.Parameter(typeof(TEntity), "entity");
            return new PageKey<TEntity>(Expression.Lambda<Func<TEntity, int>>(Expression.Property(entity, property), entity));
        }
    }

    public Task<TEntity?> GetAsync(Expression<Func<TEntity, bool>> filter, CancellationToken cancellationToken = default)
    {
        return Context.Set<TEntity>().SingleOrDefaultAsync(filter, cancellationToken);
    }

    public Task<bool> AnyAsync(Expression<Func<TEntity, bool>> filter, CancellationToken cancellationToken = default)
    {
        return Context.Set<TEntity>().AnyAsync(filter, cancellationToken);
    }

    public Task<int> CountAsync(Expression<Func<TEntity, bool>> filter, CancellationToken cancellationToken = default)
    {
        return Context.Set<TEntity>().CountAsync(filter, cancellationToken);
    }

    public virtual Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        return SaveAsync(entity, EntityState.Added, cancellationToken);
    }

    public Task UpdateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        return SaveAsync(entity, EntityState.Modified, cancellationToken);
    }

    public Task DeleteAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        return SaveAsync(entity, EntityState.Deleted, cancellationToken);
    }

    /// <remarks>
    /// One <c>DELETE</c> statement: the database's cascades apply as they do for an entity deleted with nothing loaded.
    /// Nothing deleted fails with the exception EF throws when a delete matches no row.
    /// </remarks>
    public async Task DeleteAsync(Expression<Func<TEntity, bool>> filter, CancellationToken cancellationToken = default)
    {
        if (await Context.Set<TEntity>().Where(filter).ExecuteDeleteAsync(cancellationToken) == 0)
        {
            throw new DbUpdateConcurrencyException($"No {typeof(TEntity).Name} matched the delete.");
        }
    }

    private Task SaveAsync(TEntity entity, EntityState state, CancellationToken cancellationToken)
    {
        Context.Entry(entity).State = state;
        return SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Saves the context's changes, and answers a violation of one of <see cref="ConflictMessageFor"/>'s unique indexes
    /// with <see cref="ConflictException"/>. Every write of a repository goes through it. The context forgets what it
    /// tracked afterwards, whether or not the save succeeded.
    /// </summary>
    protected async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: { } index
            } && ConflictMessageFor(index) is { } message)
        {
            throw new ConflictException(message);
        }
        finally
        {
            Context.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// The message a use case refuses with when <paramref name="index"/>, a unique index, refuses a write, or
    /// <c>null</c> for an index whose violation is unexpected. A handler checks first and answers the same message, so
    /// the index only answers a request that raced another one past that check, e.g. two registrations of one email.
    /// </summary>
    protected virtual string? ConflictMessageFor(string index)
    {
        return null;
    }
}
