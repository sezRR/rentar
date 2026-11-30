using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Paging;

namespace Rentar.Shared.Application.Data;

/// <summary>
/// A query that lists, and answers one <see cref="Page{T}"/> of its list, ordered by key. A <c>null</c>
/// <see cref="Page"/> asks for the whole list as one page: v1 never pages, and neither do use cases that need every
/// item.
/// </summary>
/// <remarks>
/// A query implements it through <see cref="IPagedQuery{TItem}"/>, which also makes it a query for a page. This
/// non-generic part is what <c>PagedQueryValidator</c> is constrained to: it checks the page of every such query, so a
/// query does not validate it itself.
/// </remarks>
public interface IPagedQuery
{
    PageRequest? Page { get; }
}

/// <summary>
/// A query that answers one <see cref="Page{T}"/> of <typeparamref name="TItem"/>, e.g.
/// <c>GetBrandsQuery(PageRequest? Page = null) : IPagedQuery&lt;Brand&gt;</c>, handled by an
/// <c>IQueryHandler&lt;GetBrandsQuery, Page&lt;Brand&gt;&gt;</c>.
/// </summary>
public interface IPagedQuery<TItem> : IPagedQuery, IQuery<Page<TItem>>;
