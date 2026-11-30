using Rentar.Modules.Findeks.Application.Queries;
using Rentar.Modules.Findeks.Contracts;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Findeks.Application;

public class FindeksModuleApi(ISender sender) : IFindeksModuleApi
{
    public Task<int> CalculateFindeksRatingAsync(CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new CalculateFindeksRatingQuery(), cancellationToken);
    }
}
