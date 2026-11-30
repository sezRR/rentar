namespace Rentar.Shared.Application.UseCases;

/// <summary>
/// The kind of use case a behavior is registered for; the key its registrations are made under, so the sender finds
/// a command's behaviors apart from a query's.
/// </summary>
public enum UseCaseKind
{
    Command,
    Query
}
