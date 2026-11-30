using Rentar.Shared.Application.UseCases;

namespace Rentar.Shared.Infrastructure.Modules;

/// <summary>
/// The behaviors a use case passes through, listed outermost first: the first added runs first and calls the next, and
/// the last added runs right around the handler. Each is added for commands, for queries or for both, and runs only for
/// the use cases of those kinds that also satisfy its constraints.
/// </summary>
public sealed class UseCasePipelineBuilder
{
    private readonly List<(Type Behavior, UseCaseKind[] Kinds)> _steps = [];

    internal IReadOnlyList<(Type Behavior, UseCaseKind[] Kinds)> Steps => _steps;

    /// <summary>
    /// Adds a behavior that commands and queries both pass through, e.g. <c>typeof(ValidationBehavior&lt;,&gt;)</c>.
    /// </summary>
    public UseCasePipelineBuilder Add(Type behavior)
    {
        return AddStep(behavior, UseCaseKind.Command, UseCaseKind.Query);
    }

    /// <summary>Adds a behavior only commands pass through.</summary>
    public UseCasePipelineBuilder AddForCommands(Type behavior)
    {
        return AddStep(behavior, UseCaseKind.Command);
    }

    /// <summary>Adds a behavior only queries pass through.</summary>
    public UseCasePipelineBuilder AddForQueries(Type behavior)
    {
        return AddStep(behavior, UseCaseKind.Query);
    }

    private UseCasePipelineBuilder AddStep(Type behavior, params UseCaseKind[] kinds)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        if (!IsOpenBehavior(behavior))
        {
            throw new ArgumentException(
                $"{behavior} is not an open generic IUseCaseBehavior<TUseCase, TResult> with those two type parameters, in that order, e.g. typeof(ValidationBehavior<,>).",
                nameof(behavior));
        }

        _steps.Add((behavior, kinds));
        return this;
    }

    /// <summary>
    /// An open generic class over exactly <c>TUseCase</c> and <c>TResult</c> that implements
    /// <c>IUseCaseBehavior&lt;TUseCase, TResult&gt;</c> with them, so the container can close it with the use case and
    /// result it is resolved for.
    /// </summary>
    private static bool IsOpenBehavior(Type type)
    {
        return type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: true }
            && type.GetGenericArguments() is [_, _] parameters
            && type.GetInterfaces().Any(i => i.IsGenericType
                && i.GetGenericTypeDefinition() == typeof(IUseCaseBehavior<,>)
                && i.GetGenericArguments().SequenceEqual(parameters));
    }
}
