using Microsoft.EntityFrameworkCore;
using Rentar.Modules.Customers.Application;
using Rentar.Modules.Customers.Application.Common.Interfaces;
using Rentar.Modules.Customers.Domain;
using Rentar.Shared.Infrastructure.Persistence;

namespace Rentar.Modules.Customers.Infrastructure.Persistence;

public class CustomerRepository(IDbContextFactory<CustomersDbContext> contextFactory) : EfEntityRepositoryBase<Customer, CustomersDbContext>(contextFactory), ICustomerRepository
{
    protected override string? ConflictMessageFor(string index)
    {
        return index == "IX_Customers_UserId" ? Messages.UserAlreadyCustomer : null;
    }
}
