namespace Rentar.Shared.Application.UseCases;

/// <summary>
/// A use case that only reads and answers with <typeparamref name="TResult"/>. Its handler is an
/// <see cref="IQueryHandler{TQuery, TResult}"/>.
/// </summary>
public interface IQuery<TResult> : IUseCase<TResult>;
