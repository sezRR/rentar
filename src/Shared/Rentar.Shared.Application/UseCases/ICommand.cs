namespace Rentar.Shared.Application.UseCases;

/// <summary>
/// A use case that changes state and hands nothing back. Its handler is an <see cref="ICommandHandler{TCommand}"/>.
/// </summary>
public interface ICommand : IUseCase<Unit>;

/// <summary>
/// A use case that changes state and hands back what the caller needs from it, e.g. the created record. Its handler is
/// an <see cref="ICommandHandler{TCommand, TResult}"/>.
/// </summary>
public interface ICommand<TResult> : IUseCase<TResult>;
