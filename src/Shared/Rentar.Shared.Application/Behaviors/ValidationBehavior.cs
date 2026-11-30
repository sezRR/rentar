using FluentValidation;
using FluentValidation.Results;
using Rentar.Shared.Application.UseCases;

namespace Rentar.Shared.Application.Behaviors;

/// <summary>
/// Runs every validator of the use case before the rest of the pipeline, and throws <see cref="ValidationException"/>
/// with all their failures together. A use case without a validator passes. Runs for commands and queries, outermost,
/// so invalid input never reads the cache, clears it or opens a transaction.
/// </summary>
public sealed class ValidationBehavior<TUseCase, TResult>(IEnumerable<IValidator<TUseCase>> validators)
    : IUseCaseBehavior<TUseCase, TResult>
{
    public async Task<TResult> HandleAsync(TUseCase useCase, UseCaseHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(useCase, cancellationToken);
            failures.AddRange(result.Errors);
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        return await next(cancellationToken);
    }
}
