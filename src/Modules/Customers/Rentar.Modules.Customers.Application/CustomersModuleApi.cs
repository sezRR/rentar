using Rentar.Modules.Customers.Application.Common.Interfaces;
using Rentar.Modules.Customers.Contracts;
using Rentar.Modules.Customers.Domain;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Customers.Application;

public class CustomersModuleApi(ICustomerRepository customerRepository) : ICustomersModuleApi
{
    public async Task<IReadOnlyList<CustomerSummary>> GetCustomersAsync(
        IReadOnlyCollection<int> customerIds,
        CancellationToken cancellationToken = default)
    {
        if (customerIds.Count == 0)
        {
            return [];
        }

        var ids = customerIds.ToArray();
        var customers = await customerRepository.GetAllAsync(c => ids.Contains(c.Id), cancellationToken);
        return customers.ConvertAll(ToSummary);
    }

    public async Task<IReadOnlyList<CustomerSummary>> GetCompanyCustomersAsync(int companyId, CancellationToken cancellationToken = default)
    {
        var customers = await customerRepository.GetAllAsync(c => c.CompanyId == companyId, cancellationToken);
        return customers.ConvertAll(ToSummary);
    }

    public async Task<CustomerSummary> GetUserCustomerAsync(int userId, CancellationToken cancellationToken = default)
    {
        var customer = await customerRepository.GetAsync(c => c.UserId == userId, cancellationToken);
        return customer is null ? null : ToSummary(customer);
    }

    private static CustomerSummary ToSummary(Customer customer)
    {
        return new CustomerSummary(customer.Id, customer.UserId, customer.CompanyId);
    }
}
