using Rentar.Modules.Companies.Application.Common.Models;
using System.Collections.Generic;
using System.Linq;

namespace Rentar.Modules.Companies.Presentation.Endpoints.V2;

/// <summary>
/// An employee as v2 returns it, with the name of its user and its roles. The names are <c>null</c> when Identity no
/// longer knows the user.
/// </summary>
public sealed record EmployeeResponse(
    int Id,
    int CompanyId,
    int UserId,
    string FirstName,
    string LastName,
    IReadOnlyList<RoleResponse> Roles)
{
    internal static EmployeeResponse From(EmployeeDetailResponse employee)
    {
        return new EmployeeResponse(
            employee.Id,
            employee.CompanyId,
            employee.UserId,
            employee.FirstName,
            employee.LastName,
            [.. employee.Roles.Select(RoleResponse.From)]);
    }
}
