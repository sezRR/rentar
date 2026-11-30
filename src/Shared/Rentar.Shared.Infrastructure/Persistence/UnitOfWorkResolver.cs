using Microsoft.Extensions.DependencyInjection;
using Rentar.Shared.Application.Data;

namespace Rentar.Shared.Infrastructure.Persistence;

/// <summary>
/// Each module registers its unit of work keyed by its Application assembly, which declares its use cases, so the
/// assembly of a use case's record names its module.
/// </summary>
internal sealed class UnitOfWorkResolver(IServiceProvider serviceProvider) : IUnitOfWorkResolver
{
    public IUnitOfWork For(Type useCase)
    {
        return serviceProvider.GetKeyedService<IUnitOfWork>(useCase.Assembly)
            ?? throw new InvalidOperationException($"{useCase.FullName} belongs to no module with a database.");
    }
}
