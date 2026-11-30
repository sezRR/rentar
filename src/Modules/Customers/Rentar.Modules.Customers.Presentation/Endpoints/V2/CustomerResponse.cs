using Rentar.Modules.Customers.Domain;

namespace Rentar.Modules.Customers.Presentation.Endpoints.V2;

/// <summary>A customer as v2 returns it; <see cref="CompanyId"/> is <c>null</c> for a customer with no company.</summary>
public sealed record CustomerResponse(int Id, int UserId, int? CompanyId)
{
    internal static CustomerResponse From(Customer customer)
    {
        return new CustomerResponse(customer.Id, customer.UserId, customer.CompanyId);
    }
}
