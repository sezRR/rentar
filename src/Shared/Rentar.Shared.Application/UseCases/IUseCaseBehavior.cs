namespace Rentar.Shared.Application.UseCases;

/// <summary>
/// The rest of the pipeline from one behavior inward, ending at the handler. A behavior passes on the cancellation
/// token it was given, or one of its own when the work it starts outlives its caller, as a cache fill shared by several
/// callers does.
/// </summary>
public delegate Task<TResult> UseCaseHandlerDelegate<TResult>(CancellationToken cancellationToken);

/// <summary>
/// Work around a use case's handler, such as validation or a transaction, written once for every kind of use case.
/// Calls <c>next</c> to run the rest of the pipeline, or answers without it.
/// </summary>
/// <remarks>
/// <c>AddUseCasePipeline</c> lists the behaviors in the order a use case passes through them and says for each whether
/// it runs for commands, queries or both. A behavior constrained to a marker, e.g. <c>where TQuery : ICachedQuery</c>,
/// runs only for the use cases that implement it. A command that hands nothing back runs with <see cref="Unit"/> as its
/// result.
/// </remarks>
public interface IUseCaseBehavior<in TUseCase, TResult>
{
    Task<TResult> HandleAsync(TUseCase useCase, UseCaseHandlerDelegate<TResult> next, CancellationToken cancellationToken);
}
