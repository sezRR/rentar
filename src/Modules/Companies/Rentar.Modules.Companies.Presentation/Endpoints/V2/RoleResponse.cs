using Rentar.Modules.Companies.Domain;
using System.Collections.Generic;

namespace Rentar.Modules.Companies.Presentation.Endpoints.V2;

/// <summary>A company role as v2 returns it, with the permissions it grants.</summary>
public sealed record RoleResponse(int Id, int CompanyId, string Name, IReadOnlyList<string> Permissions, bool IsPredefined)
{
    internal static RoleResponse From(Role role)
    {
        return new RoleResponse(role.Id, role.CompanyId, role.Name, [.. role.Permissions], role.IsPredefined);
    }
}
