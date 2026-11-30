namespace Rentar.Shared.Kernel.Paging;

/// <summary>A page whatever the type of its items, for code that only needs to know how many it holds.</summary>
public interface IPage
{
    int Count { get; }
}
