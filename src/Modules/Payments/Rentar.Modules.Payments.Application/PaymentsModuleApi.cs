using Rentar.Modules.Payments.Application.Commands;
using Rentar.Modules.Payments.Contracts;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Modules.Payments.Application;

public class PaymentsModuleApi(ISender sender) : IPaymentsModuleApi
{
    public Task<bool> PayAsync(CancellationToken cancellationToken = default)
    {
        return sender.SendAsync(new TakePaymentCommand(), cancellationToken);
    }
}
