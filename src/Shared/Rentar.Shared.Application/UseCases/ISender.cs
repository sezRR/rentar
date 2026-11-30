namespace Rentar.Shared.Application.UseCases;

/// <summary>
/// Runs a use case: finds the handler of the record it is given and runs it inside the behaviors registered for the
/// record's kind, in the caller's scope. The one way to run a use case; a handler injected directly would run without
/// its behaviors.
/// </summary>
public interface ISender
{
    /// <summary>
    /// Runs a command or query that answers, e.g. <c>await sender.SendAsync(new GetCarByIdQuery(id))</c>.
    /// </summary>
    Task<TResult> SendAsync<TResult>(IUseCase<TResult> useCase, CancellationToken cancellationToken = default);

    /// <summary>Runs a command that hands nothing back.</summary>
    Task SendAsync(ICommand command, CancellationToken cancellationToken = default);
}
