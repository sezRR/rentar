using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Rentar.Shared.Kernel.Paging;
using System;

namespace Rentar.Shared.Presentation.Endpoints;

/// <summary>
/// Responses for the RESTful endpoints (v2 onwards). Resources are returned as they are, without the v1
/// envelope, and lists as one <see cref="PagedResponse{T}"/>; failures thrown by the services become RFC 9457 problem
/// details in <c>ApiExceptionHandler</c>.
/// </summary>
public static class RestResults
{
    public static ProblemHttpResult NotFound(string resource, int id)
    {
        return TypedResults.Problem(detail: $"{resource} {id} was not found.", statusCode: StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Answers 200 with the page as every v2 list answers: <c>{ items, page: { hasMore, nextCursor } }</c>.
    /// </summary>
    public static Ok<PagedResponse<T>> Paged<T>(Page<T> page)
    {
        var nextCursor = page.NextAfter is { } after ? PageCursor.Encode(after) : null;
        return TypedResults.Ok(new PagedResponse<T>(page.Items, new PageInfo(page.HasMore, nextCursor)));
    }

    /// <summary>As <see cref="Paged{T}(Page{T})"/>, with each item turned into its response first.</summary>
    public static Ok<PagedResponse<TResponse>> Paged<T, TResponse>(Page<T> page, Func<T, TResponse> toResponse)
    {
        return Paged(page.Map(toResponse));
    }

    /// <summary>
    /// Answers 201 with the new resource's URL, which is the collection it was posted to followed by its id.
    /// </summary>
    public static Created<T> Created<T>(HttpRequest request, int id, T resource)
    {
        var collection = $"{request.PathBase}{request.Path}".TrimEnd('/');
        return TypedResults.Created($"{collection}/{id}", resource);
    }
}
