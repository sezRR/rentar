using Rentar.Modules.Companies.Application.Common.Interfaces;
using Rentar.Modules.Companies.Contracts.Events;
using Rentar.Shared.Application.Transactions;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Exceptions;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Rentar.Modules.Companies.Application.Employees.Commands;

/// <summary>
/// Removes the Identity user <see cref="UserId"/> from every company they work at, publishing
/// <see cref="EmployeeRemovedEvent"/> for each. Nobody acts for a company here: the user is gone from Identity's point
/// of view, e.g. deactivated, so no permission is checked.
/// </summary>
/// <remarks>
/// Throws <see cref="BusinessRuleException"/>, and removes nothing, when the user is the last employee holding every
/// permission at one of the companies; ask <c>ICompaniesModuleApi.IsLastFullAccessEmployeeAsync</c> first. Run for an
/// event, it is retried then, and succeeds once another employee holds every permission.
/// </remarks>
public sealed record RemoveUserFromCompaniesCommand(int UserId);

public sealed class RemoveUserFromCompaniesCommandHandler(IEmployeeRepository employeeRepository, IEventPublisher eventPublisher)
    : ICommandHandler<RemoveUserFromCompaniesCommand>
{
    [Transactional]
    public async Task HandleAsync(RemoveUserFromCompaniesCommand command, CancellationToken cancellationToken = default)
    {
        var employments = await employeeRepository.GetAllAsync(e => e.UserId == command.UserId, cancellationToken);

        // Company by company in id order, so two removals spanning the same companies lock them in the same order.
        foreach (var employment in employments.OrderBy(e => e.CompanyId))
        {
            // Removals from the company take turns, so two owners leaving at once can not both see the other stay.
            await employeeRepository.LockRemovalsAsync(employment.CompanyId, cancellationToken);

            var employees = await employeeRepository.GetByCompanyAsync(employment.CompanyId, cancellationToken);
            if (FullAccess.IsLastHeldBy(employees.Single(e => e.Id == employment.Id), employees))
            {
                throw new BusinessRuleException(Messages.CompanyNeedsFullAccessEmployee);
            }

            // The database removes the role grants with the employee.
            await employeeRepository.DeleteAsync(e => e.Id == employment.Id, cancellationToken);

            await eventPublisher.PublishAsync(new EmployeeRemovedEvent(employment.CompanyId, employment.UserId), cancellationToken);
        }
    }
}
