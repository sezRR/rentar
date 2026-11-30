namespace Rentar.Shared.Application.UseCases;

/// <summary>
/// A record describing one use case whose handler answers with <typeparamref name="TResult"/>. A record implements it
/// through its kind: <see cref="ICommand"/>, <see cref="ICommand{TResult}"/> or <see cref="IQuery{TResult}"/>. Callers
/// run it with <see cref="ISender"/>.
/// </summary>
public interface IUseCase<TResult>;
