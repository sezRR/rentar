using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Rentar.Modules.Customers.Application;
using Rentar.Modules.Customers.Application.Commands;
using Rentar.Modules.Customers.Application.Queries;
using Rentar.Modules.Customers.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Customers.Presentation.Endpoints.V1;

public class CustomersEndpoints : IEndpoint
{
    public void MapEndpoints(IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Customers", "customers", 1.0);

        group.MapGet("/getall", GetAll);
        group.MapGet("/getcustomersbyuserid", GetCustomersByUserId);
        group.MapPost("/add", Add);
    }

    private static async Task<Ok<V1Response<List<Customer>>>> GetAll(
        ISender sender,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetCustomersQuery(), cancellationToken)).Items, Messages.CustomersListed);
    }

    private static async Task<Ok<V1Response<List<Customer>>>> GetCustomersByUserId(
        ISender sender,
        int userId,
        CancellationToken cancellationToken)
    {
        return V1Results.Ok((await sender.SendAsync(new GetCustomersByUserQuery(userId), cancellationToken)).Items, null);
    }

    private static async Task<Ok<V1Response>> Add(
        ISender sender,
        CreateCustomerCommand command,
        CancellationToken cancellationToken)
    {
        await sender.SendAsync(command, cancellationToken);
        return V1Results.Ok(Messages.CustomerAdded);
    }
}
