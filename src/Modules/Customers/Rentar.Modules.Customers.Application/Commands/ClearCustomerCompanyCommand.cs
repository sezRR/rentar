using Rentar.Modules.Customers.Application.Common.Interfaces;
using Rentar.Shared.Application.UseCases;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Customers.Application.Commands;

/// <summary>
/// The Identity user <see cref="UserId"/> no longer works at the Companies company <see cref="CompanyId"/>, so their
/// customer account stops renting for it and becomes one with no partner company. A customer of another company, or
/// none, stays as it is.
/// </summary>
public sealed record ClearCustomerCompanyCommand(int UserId, int CompanyId);

public sealed class ClearCustomerCompanyCommandHandler(ICustomerRepository customerRepository) : ICommandHandler<ClearCustomerCompanyCommand>
{
    public async Task HandleAsync(ClearCustomerCompanyCommand command, CancellationToken cancellationToken = default)
    {
        var customer = await customerRepository.GetAsync(
            c => c.UserId == command.UserId && c.CompanyId == command.CompanyId,
            cancellationToken);

        if (customer is null)
        {
            return;
        }

        await customerRepository.UpdateAsync(customer.WithoutCompany(), cancellationToken);
    }
}
