using Rentar.Shared.Kernel.Events;
using System.Reflection;
using System.Text.Json;

namespace Rentar.Shared.Infrastructure.Messaging;

/// <summary>
/// Turns events into outbox content and back. Only the events the modules' Contracts declare are read back, so the
/// outbox never makes the application load a type named by stored data.
/// </summary>
public sealed class IntegrationEventSerializer
{
    private readonly Dictionary<string, Type> _eventTypes;

    public IntegrationEventSerializer(IEnumerable<MessagingModule> modules)
    {
        _eventTypes = modules
            .SelectMany(module => module.ContractsAssembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IIntegrationEvent).IsAssignableFrom(type))
            .ToDictionary(type => type.FullName!, StringComparer.Ordinal);
    }

    public (string Type, string Content) Serialize(IIntegrationEvent integrationEvent)
    {
        var type = integrationEvent.GetType();
        if (!_eventTypes.ContainsKey(type.FullName!))
        {
            throw new InvalidOperationException($"{type.FullName} is not declared in the Contracts of a module with messaging.");
        }

        return (type.FullName!, JsonSerializer.Serialize(integrationEvent, type));
    }

    public IIntegrationEvent Deserialize(string type, string content)
    {
        if (!_eventTypes.TryGetValue(type, out var eventType))
        {
            throw new InvalidOperationException($"No module declares the event {type}.");
        }

        return (IIntegrationEvent)JsonSerializer.Deserialize(content, eventType)!;
    }
}

/// <summary>
/// A module with messaging: its Contracts declare the events it publishes, and its Application the handlers that react
/// to other modules' events. Registered once per module, for what needs to know them without a scope.
/// </summary>
public sealed record MessagingModule(Assembly ContractsAssembly, Assembly ApplicationAssembly);
