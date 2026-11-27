using Microsoft.Extensions.DependencyInjection;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Kernel.Events;
using Xunit;

namespace Rentar.ArchitectureTests;

/// <summary>
/// Modules react to each other through integration events: the publisher declares each event in its Contracts, every
/// subscriber adapts it to one of its own use cases, and events are published inside the publisher's transaction, so
/// an event is stored in the outbox exactly when the change it tells about commits.
/// </summary>
public class EventTests
{
    [Fact]
    public void EveryEvent_IsASealedRecord_NamedWithTheEventSuffix_InItsModulesContractsEventsNamespace()
    {
        var problems = new List<string>();

        foreach (var integrationEvent in Events())
        {
            var assembly = RentarAssembly.Parse(integrationEvent.Assembly.GetName().Name!);
            var expectedNamespace = $"Rentar.Modules.{assembly.Module}.Contracts.Events";

            if (assembly.Layer != "Contracts" || integrationEvent.Namespace != expectedNamespace)
            {
                problems.Add($"{integrationEvent.FullName} should be {expectedNamespace}.{integrationEvent.Name}");
            }

            if (!integrationEvent.IsSealed || integrationEvent.GetMethod("<Clone>$") is null)
            {
                problems.Add($"{integrationEvent.Name} should be a sealed record");
            }

            if (!integrationEvent.Name.EndsWith("Event", StringComparison.Ordinal))
            {
                problems.Add($"{integrationEvent.Name} should be named {integrationEvent.Name}Event");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void EveryEvent_HasASubscriber()
    {
        var handled = UseCaseTests.ApplicationLayers()
            .SelectMany(EventHandlersIn)
            .SelectMany(HandledEventsOf)
            .ToHashSet();

        var unheard = Events()
            .Where(integrationEvent => !handled.Contains(integrationEvent))
            .Select(integrationEvent => $"{integrationEvent.Name} is published but no module reacts to it");

        Assert.Empty(unheard);
    }

    [Theory]
    [MemberData(nameof(UseCaseTests.ApplicationAssemblies), MemberType = typeof(UseCaseTests))]
    public void EveryEventHandler_IsSealed_AndHandlesOneEventNamedAfterIt(string assemblyName)
    {
        var problems = new List<string>();

        foreach (var handler in EventHandlersIn(RentarAssembly.Parse(assemblyName)))
        {
            var handled = HandledEventsOf(handler).ToList();
            if (handled.Count != 1)
            {
                problems.Add($"{handler.Name} handles {handled.Count} events instead of one");
                continue;
            }

            if (!handler.IsSealed)
            {
                problems.Add($"{handler.Name} is not sealed");
            }

            var expected = $"{assemblyName}.EventHandlers.{handled[0].Name}Handler";
            if (handler.FullName != expected)
            {
                problems.Add($"{handler.FullName} should be {expected}");
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>The dispatcher finds an event's handlers as the event's handler interface, and resolves each by its own type.</summary>
    [Fact]
    public void EveryEventHandler_IsRegisteredByItsModule()
    {
        using var scope = UseCaseTests.ModuleProvider.Value.CreateScope();

        var missing = UseCaseTests.ApplicationLayers()
            .SelectMany(EventHandlersIn)
            .SelectMany(handler => HandledEventsOf(handler).Select(handled => (Handler: handler, Event: handled)))
            .Where(pair => !UseCaseTests.IsRegistered(pair.Handler)
                || !scope.ServiceProvider.GetServices(typeof(IIntegrationEventHandler<>).MakeGenericType(pair.Event))
                    .Any(handler => handler!.GetType() == pair.Handler))
            .Select(pair => pair.Handler.FullName);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Outside a transaction the outbox write would not commit or roll back with the use case's own, so whatever
    /// publishes is a command handler, which runs in its module's transaction. The publisher checks it at runtime too.
    /// </summary>
    [Theory]
    [MemberData(nameof(UseCaseTests.ApplicationAssemblies), MemberType = typeof(UseCaseTests))]
    public void EveryPublisher_IsACommandHandler(string assemblyName)
    {
        var publishers = RentarAssembly.Parse(assemblyName).Load().GetTypes()
            .Where(type => type.GetConstructors()
                .Any(constructor => constructor.GetParameters().Any(parameter => parameter.ParameterType == typeof(IEventPublisher))));

        var problems = publishers
            .Where(publisher => !UseCaseRegistrationExtensions.HandledInterfacesOf(publisher)
                .Any(handled => handled.GetGenericTypeDefinition() != typeof(IQueryHandler<,>)))
            .Select(publisher => $"{publisher.Name} publishes events, so it should be a command handler, which runs in a transaction");

        Assert.Empty(problems);
    }

    private static IEnumerable<Type> Events()
    {
        return RentarAssembly.All
            .Where(assembly => assembly.IsModule)
            .SelectMany(assembly => assembly.Load().GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IIntegrationEvent).IsAssignableFrom(type));
    }

    private static IEnumerable<Type> EventHandlersIn(RentarAssembly assembly)
    {
        return assembly.Load().GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && HandledEventsOf(type).Any());
    }

    /// <summary>The events a type handles, from the closed <see cref="IIntegrationEventHandler{TEvent}"/> it implements.</summary>
    private static IEnumerable<Type> HandledEventsOf(Type type)
    {
        return type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
            .Select(i => i.GetGenericArguments()[0]);
    }
}
