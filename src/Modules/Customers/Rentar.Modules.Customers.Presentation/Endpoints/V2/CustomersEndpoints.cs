using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Customers.Application.Commands;
using Rentar.Modules.Customers.Application.Queries;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Customers.Presentation.Endpoints.V2;

public class CustomersEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Customers", "customers", 2.0);

        group.MapGet("/", GetAll)
            .ProducesValidationProblem();
        group.MapGet("/{id:int}", GetById)
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/", Create)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// Lists one page of customers, optionally only those of a user.
    /// </summary>
    private static async Task<Ok<PagedResponse<CustomerResponse>>> GetAll(
        ISender sender,
        int? userId,
        [AsParameters] PageParameters paging,
        CancellationToken cancellationToken)
    {
        var customers = userId is { } user
            ? await sender.SendAsync(new GetCustomersByUserQuery(user, paging.ToRequest()), cancellationToken)
            : await sender.SendAsync(new GetCustomersQuery(paging.ToRequest()), cancellationToken);

        return RestResults.Paged(customers, CustomerResponse.From);
    }

    private static async Task<Results<Ok<CustomerResponse>, ProblemHttpResult>> GetById(
        ISender sender,
        int id,
        CancellationToken cancellationToken)
    {
        var customer = await sender.SendAsync(new GetCustomerByIdQuery(id), cancellationToken);
        return customer is null ? RestResults.NotFound("Customer", id) : TypedResults.Ok(CustomerResponse.From(customer));
    }

    private static async Task<Created<CustomerResponse>> Create(
        ISender sender,
        HttpRequest request,
        CreateCustomerCommand command,
        CancellationToken cancellationToken)
    {
        var customer = await sender.SendAsync(command, cancellationToken);
        return RestResults.Created(request, customer.Id, CustomerResponse.From(customer));
    }
}
