using Rentar.Modules.Customers.Application;
using Rentar.Modules.Customers.Application.Common.Interfaces;
using Rentar.Modules.Customers.Domain;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Customers.Infrastructure.Persistence;

public class CustomerRepository(CustomersDbContext context) : EfEntityRepositoryBase<Customer, CustomersDbContext>(context), ICustomerRepository
{
    protected override string? ConflictMessageFor(string index)
    {
        return index == "IX_Customers_UserId" ? Messages.UserAlreadyCustomer : null;
    }
}
