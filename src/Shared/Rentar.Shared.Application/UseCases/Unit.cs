namespace Rentar.Shared.Application.UseCases;

/// <summary>
/// The result of a command that hands nothing back, so that the pipeline can treat every use case as one that answers.
/// Callers never see it: sending an <see cref="ICommand"/> returns a plain <see cref="Task"/>.
/// </summary>
public readonly record struct Unit
{
    public static readonly Unit Value = default;
}
