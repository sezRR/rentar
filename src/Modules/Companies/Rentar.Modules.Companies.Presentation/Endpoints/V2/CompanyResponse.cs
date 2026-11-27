using Rentar.Modules.Companies.Domain;

namespace Rentar.Modules.Companies.Presentation.Endpoints.V2;

/// <summary>A company as v2 returns it; its employees and roles have endpoints of their own.</summary>
public sealed record CompanyResponse(int Id, string Name)
{
    internal static CompanyResponse From(Company company)
    {
        return new CompanyResponse(company.Id, company.Name);
    }
}
