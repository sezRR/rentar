using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Rentar.Shared.Application.Caching;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Application.Validation;
using Rentar.Shared.Infrastructure;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Infrastructure.Persistence;
using System.Reflection;
using Xunit;

namespace Rentar.ArchitectureTests;

/// <summary>
/// Application logic lives in use cases: a record describing the use case and one sealed handler for it, next to
/// each other. No service class is left to gather unrelated operations.
/// </summary>
public class UseCaseTests
{
    /// <summary>Every module's registrations, as the host adds them, with the shared ones they build on.</summary>
    internal static readonly Lazy<IServiceCollection> ModuleServices = new(RegisterModules);

    /// <summary>
    /// <see cref="ModuleServices"/> built the way the host builds them: a singleton that captures a scoped service
    /// fails the build. No database is contacted.
    /// </summary>
    internal static readonly Lazy<ServiceProvider> ModuleProvider = new(() =>
        ModuleServices.Value.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }));

    public static TheoryData<string> ApplicationAssemblies()
    {
        return new TheoryData<string>(ApplicationLayers().Select(assembly => assembly.Name));
    }

    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void ApplicationLayer_HasNoManagersOrServices(string assemblyName)
    {
        var leftovers = RentarAssembly.Parse(assemblyName).Load().GetTypes()
            .Where(type => type.Name.EndsWith("Manager", StringComparison.Ordinal)
                || (type.IsInterface && type.Name.StartsWith('I') && type.Name.EndsWith("Service", StringComparison.Ordinal)))
            .Select(type => type.FullName);

        Assert.Empty(leftovers);
    }

    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void EveryHandler_IsSealed_AndHandlesOneRecordNamedAfterIt(string assemblyName)
    {
        var problems = new List<string>();

        foreach (var handler in HandlersIn(RentarAssembly.Parse(assemblyName)))
        {
            var handled = UseCaseRegistrationExtensions.HandledInterfacesOf(handler).ToList();
            if (handled.Count != 1)
            {
                problems.Add($"{handler.Name} handles {handled.Count} use cases instead of one");
                continue;
            }

            var useCase = handled[0].GetGenericArguments()[0];

            if (!handler.IsSealed)
            {
                problems.Add($"{handler.Name} is not sealed");
            }

            if (useCase.GetMethod("<Clone>$") is null)
            {
                problems.Add($"{useCase.Name}, handled by {handler.Name}, is not a record");
            }

            if (handler.Name != $"{useCase.Name}Handler" || handler.Namespace != useCase.Namespace)
            {
                problems.Add($"{handler.FullName} should be {useCase.Namespace}.{useCase.Name}Handler");
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>
    /// The pipeline finds the unit of work of a command's module by the assembly that declares the command, so a use case
    /// record lives in its handler's assembly, the module's Application.
    /// </summary>
    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void EveryUseCase_IsDeclaredInItsHandlersAssembly(string assemblyName)
    {
        var problems = HandlersIn(RentarAssembly.Parse(assemblyName))
            .SelectMany(handler => UseCaseRegistrationExtensions.HandledInterfacesOf(handler)
                .Select(handled => (Handler: handler, UseCase: handled.GetGenericArguments()[0])))
            .Where(pair => pair.UseCase.Assembly != pair.Handler.Assembly)
            .Select(pair => $"{pair.UseCase.FullName} should be declared in {pair.Handler.Assembly.GetName().Name}, next to {pair.Handler.Name}");

        Assert.Empty(problems);
    }

    /// <summary>
    /// Transactions belong to each module's unit of work. An ambient <c>System.Transactions</c> transaction would not hold
    /// what the unit of work commits, and a component that looks for one would find none.
    /// </summary>
    [Fact]
    public void NoAssembly_UsesAmbientTransactions()
    {
        var users = RentarAssembly.All
            .Where(assembly => assembly.Load().GetReferencedAssemblies()
                .Any(reference => reference.Name is "System.Transactions" or "System.Transactions.Local"))
            .Select(assembly => assembly.Name);

        Assert.Empty(users);
    }

    /// <summary>
    /// A command is <c>&lt;UseCase&gt;Command</c> in a <c>Commands</c> namespace, a query <c>&lt;UseCase&gt;Query</c> in
    /// a <c>Queries</c> namespace, so what a use case does shows in its name and where it lives.
    /// </summary>
    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void EveryUseCase_IsNamedAndFiledAfterItsKind(string assemblyName)
    {
        var problems = new List<string>();

        foreach (var useCase in UseCasesIn(RentarAssembly.Parse(assemblyName)))
        {
            var (suffix, folder) = IsQuery(useCase) ? ("Query", "Queries") : ("Command", "Commands");

            if (!useCase.Name.EndsWith(suffix, StringComparison.Ordinal))
            {
                problems.Add($"{useCase.Name} is a {suffix.ToLowerInvariant()}, so it should be named {useCase.Name}{suffix}");
            }

            if (useCase.Namespace?.EndsWith($".{folder}", StringComparison.Ordinal) != true)
            {
                problems.Add($"{useCase.FullName} is a {suffix.ToLowerInvariant()}, so it belongs in a {folder} namespace");
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>
    /// The sender runs a use case by finding the one handler of its record, so a record with no handler fails the first
    /// time it is sent, and one with two has no single handler to find.
    /// </summary>
    [Fact]
    public void EveryUseCase_HasExactlyOneHandler()
    {
        var handlersByUseCase = ApplicationLayers()
            .SelectMany(HandlersIn)
            .SelectMany(handler => UseCaseRegistrationExtensions.HandledInterfacesOf(handler)
                .Select(handled => (UseCase: handled.GetGenericArguments()[0], Handler: handler)))
            .GroupBy(pair => pair.UseCase)
            .ToDictionary(group => group.Key, group => group.Select(pair => pair.Handler.Name).ToList());

        var problems = ApplicationLayers()
            .SelectMany(UseCasesIn)
            .Select(useCase => handlersByUseCase.GetValueOrDefault(useCase, []) switch
            {
                [] => $"{useCase.Name} has no handler",
                [_] => null,
                var handlers => $"{useCase.Name} has {handlers.Count} handlers: {string.Join(", ", handlers)}"
            })
            .OfType<string>();

        Assert.Empty(problems);
    }

    /// <summary>
    /// A use case is a sealed record of exactly one kind: <see cref="ICommand"/>, <see cref="ICommand{TResult}"/> or
    /// <see cref="IQuery{TResult}"/>. The sender picks the handler by the record's own type and its kind, so a record
    /// derived from another, or of two kinds, would have no single handler to run.
    /// </summary>
    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void EveryUseCase_IsASealedRecord_OfExactlyOneKind(string assemblyName)
    {
        var problems = new List<string>();

        foreach (var useCase in UseCasesIn(RentarAssembly.Parse(assemblyName)))
        {
            if (!useCase.IsSealed || useCase.GetMethod("<Clone>$") is null)
            {
                problems.Add($"{useCase.Name} should be a sealed record");
            }

            var kinds = KindsOf(useCase).ToList();
            if (kinds.Count != 1)
            {
                problems.Add($"{useCase.Name} is of {kinds.Count} kinds ({string.Join(", ", kinds.Select(NameOf))}) instead of one");
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>
    /// A use case runs through <see cref="ISender"/>, which wraps its handler in the pipeline's behaviors. A handler
    /// taken as a parameter, by a constructor or an endpoint, would run without them: unvalidated, uncached, and a
    /// command outside any transaction.
    /// </summary>
    [Fact]
    public void NoCode_TakesAUseCaseHandler()
    {
        const BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        var problems = RentarAssembly.All
            .SelectMany(assembly => assembly.Load().GetTypes())
            .SelectMany(type => type.GetConstructors(declared).Cast<MethodBase>().Concat(type.GetMethods(declared))
                .SelectMany(method => method.GetParameters()
                    .Where(parameter => IsUseCaseHandler(parameter.ParameterType))
                    .Select(parameter => $"{type.FullName}.{method.Name} takes {parameter.ParameterType} {parameter.Name}; send the use case with ISender")));

        Assert.Empty(problems);
    }

    /// <summary>
    /// Handlers, repositories and the module contexts live for a scope; whatever lives longer must not hold one, or one
    /// request's context would serve the next.
    /// </summary>
    [Fact]
    public void ModuleServices_Build_WithNoSingletonHoldingAScopedService()
    {
        Assert.NotNull(ModuleProvider.Value);
    }

    /// <summary>
    /// The sender resolves a use case's handler and its kind's behaviors when the use case is sent. The behaviors are
    /// open generics, which building the container does not check, so this resolves them for every use case: a service
    /// missing from either fails here rather than on a request.
    /// </summary>
    [Fact]
    public void EveryUseCase_ResolvesItsHandlerAndBehaviors()
    {
        using var scope = ModuleProvider.Value.CreateScope();
        var problems = new List<string>();

        foreach (var useCase in ApplicationLayers().SelectMany(UseCasesIn))
        {
            var (kind, result, handler) = PipelineOf(useCase);
            try
            {
                scope.ServiceProvider.GetRequiredService(handler);
                _ = scope.ServiceProvider.GetKeyedServices(typeof(IUseCaseBehavior<,>).MakeGenericType(useCase, result), kind).ToList();
            }
            catch (Exception exception)
            {
                problems.Add($"{useCase.Name}: {exception.Message}");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void EveryHandler_IsRegisteredByItsModule()
    {
        var missing = ApplicationLayers()
            .SelectMany(HandlersIn)
            .SelectMany(UseCaseRegistrationExtensions.HandledInterfacesOf)
            .Where(handled => !IsRegistered(handled))
            .Select(handled => handled.ToString());

        Assert.Empty(missing);
    }

    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void EveryValidator_IsSealed_AndValidatesAUseCaseNamedAfterIt(string assemblyName)
    {
        var assembly = RentarAssembly.Parse(assemblyName);
        var handledUseCases = HandlersIn(assembly)
            .SelectMany(UseCaseRegistrationExtensions.HandledInterfacesOf)
            .Select(handled => handled.GetGenericArguments()[0])
            .ToHashSet();
        var problems = new List<string>();

        foreach (var validator in ValidatorsIn(assembly))
        {
            var useCase = ValidatedUseCaseOf(validator);
            if (useCase is null)
            {
                problems.Add($"{validator.Name} does not derive from UseCaseValidator<TUseCase>");
                continue;
            }

            if (!validator.IsSealed)
            {
                problems.Add($"{validator.Name} is not sealed");
            }

            if (validator.Name != $"{useCase.Name}Validator" || validator.Namespace != useCase.Namespace)
            {
                problems.Add($"{validator.FullName} should be {useCase.Namespace}.{useCase.Name}Validator");
            }

            if (!handledUseCases.Contains(useCase))
            {
                problems.Add($"{validator.Name} validates {useCase.Name}, which no handler handles, so it never runs");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void EveryValidator_IsRegisteredByItsModule()
    {
        var missing = ApplicationLayers()
            .SelectMany(ValidatorsIn)
            .Select(ValidatedUseCaseOf)
            .OfType<Type>()
            .Select(useCase => typeof(IValidator<>).MakeGenericType(useCase))
            .Where(service => !IsRegistered(service))
            .Select(service => service.ToString());

        Assert.Empty(missing);
    }

    /// <summary>
    /// One <see cref="PagedQueryValidator{TQuery}"/> is registered for every module, as an open generic constrained to
    /// <see cref="IPagedQuery"/>: every paged query gets it, and the container leaves it
    /// out for every other query rather than failing to resolve its validators.
    /// </summary>
    [Fact]
    public void ThePagingValidator_ChecksEveryPagedQuery_AndNoOther()
    {
        using var scope = ModuleProvider.Value.CreateScope();
        var problems = new List<string>();

        foreach (var query in ApplicationLayers()
            .SelectMany(HandlersIn)
            .SelectMany(UseCaseRegistrationExtensions.HandledInterfacesOf)
            .Where(handled => handled.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))
            .Select(handled => handled.GetGenericArguments()[0]))
        {
            var isPaged = typeof(IPagedQuery).IsAssignableFrom(query);
            var getsPagingValidator = scope.ServiceProvider.GetServices(typeof(IValidator<>).MakeGenericType(query))
                .Any(validator => validator!.GetType() is { IsGenericType: true } type
                    && type.GetGenericTypeDefinition() == typeof(PagedQueryValidator<>));

            if (isPaged != getsPagingValidator)
            {
                problems.Add(isPaged
                    ? $"{query.Name} is paged, but PagedQueryValidator does not check it"
                    : $"{query.Name} is not paged, but PagedQueryValidator checks it");
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>
    /// A paged query is an <see cref="IPagedQuery{TItem}"/>, which also makes it a query for a page. The non-generic
    /// <see cref="IPagedQuery"/> on its own, which the paging validator is constrained to, would let a query that pages
    /// answer something other than a page.
    /// </summary>
    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void EveryPagedQuery_AnswersAPage(string assemblyName)
    {
        var problems = RentarAssembly.Parse(assemblyName).Load().GetTypes()
            .Where(type => !type.IsInterface && typeof(IPagedQuery).IsAssignableFrom(type))
            .Where(type => !type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IPagedQuery<>)))
            .Select(type => $"{type.Name} is an IPagedQuery but not an IPagedQuery<TItem>, so it need not answer a page");

        Assert.Empty(problems);
    }

    /// <summary>
    /// The cache behaviors only run for the kind of use case their marker belongs to, so a marker anywhere else would
    /// silently do nothing: <see cref="ICachedQuery"/> is for a query record, <see cref="IInvalidatesCache"/> for a
    /// command record.
    /// </summary>
    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void EveryCacheMarker_IsOnAUseCaseItAppliesTo(string assemblyName)
    {
        var problems = new List<string>();

        foreach (var type in RentarAssembly.Parse(assemblyName).Load().GetTypes())
        {
            if (typeof(ICachedQuery).IsAssignableFrom(type) && !IsQuery(type))
            {
                problems.Add($"{type.Name} is an ICachedQuery, which only applies to a query");
            }

            if (typeof(IInvalidatesCache).IsAssignableFrom(type) && !IsCommand(type))
            {
                problems.Add($"{type.Name} is an IInvalidatesCache, which only applies to a command");
            }
        }

        Assert.Empty(problems);
    }

    internal static IEnumerable<RentarAssembly> ApplicationLayers()
    {
        return RentarAssembly.All.Where(assembly => assembly is { IsModule: true, Layer: "Application" });
    }

    private static IEnumerable<Type> HandlersIn(RentarAssembly assembly)
    {
        return assembly.Load().GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && UseCaseRegistrationExtensions.HandledInterfacesOf(type).Any());
    }

    /// <summary>
    /// The use case records an assembly declares: every type that implements <see cref="IUseCase{TResult}"/>.
    /// </summary>
    private static IEnumerable<Type> UseCasesIn(RentarAssembly assembly)
    {
        return assembly.Load().GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.GetInterfaces()
                .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IUseCase<>)));
    }

    /// <summary>
    /// The kind markers a type implements, of <see cref="ICommand"/>, <see cref="ICommand{TResult}"/> and
    /// <see cref="IQuery{TResult}"/>.
    /// </summary>
    private static IEnumerable<Type> KindsOf(Type type)
    {
        return type.GetInterfaces().Where(i => i == typeof(ICommand)
            || (i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(ICommand<>) || i.GetGenericTypeDefinition() == typeof(IQuery<>))));
    }

    /// <summary>A kind's name as written in code, e.g. <c>IQuery&lt;&gt;</c> rather than <c>IQuery`1</c>.</summary>
    private static string NameOf(Type kind)
    {
        return kind.IsGenericType ? $"{kind.Name[..kind.Name.IndexOf('`')]}<>" : kind.Name;
    }

    /// <summary>
    /// A closed handler interface, e.g. <c>IQueryHandler&lt;GetBrandsQuery, Page&lt;Brand&gt;&gt;</c>. An open one,
    /// such as the <c>TQuery</c> a generic type is written over, names no use case a caller could run.
    /// </summary>
    private static bool IsUseCaseHandler(Type type)
    {
        return type is { IsGenericType: true, ContainsGenericParameters: false }
            && type.GetGenericTypeDefinition() is var definition
            && (definition == typeof(ICommandHandler<>) || definition == typeof(ICommandHandler<,>) || definition == typeof(IQueryHandler<,>));
    }

    /// <summary>
    /// What the sender resolves to run a use case: the kind its behaviors are registered under, the result they run
    /// with, and its handler's interface.
    /// </summary>
    private static (UseCaseKind Kind, Type Result, Type Handler) PipelineOf(Type useCase)
    {
        var kind = KindsOf(useCase).Single();
        if (kind == typeof(ICommand))
        {
            return (UseCaseKind.Command, typeof(Unit), typeof(ICommandHandler<>).MakeGenericType(useCase));
        }

        var result = kind.GetGenericArguments()[0];
        return kind.GetGenericTypeDefinition() == typeof(IQuery<>)
            ? (UseCaseKind.Query, result, typeof(IQueryHandler<,>).MakeGenericType(useCase, result))
            : (UseCaseKind.Command, result, typeof(ICommandHandler<,>).MakeGenericType(useCase, result));
    }

    private static bool IsQuery(Type type)
    {
        return KindsOf(type).Any(kind => kind.IsGenericType && kind.GetGenericTypeDefinition() == typeof(IQuery<>));
    }

    private static bool IsCommand(Type type)
    {
        return KindsOf(type).Any(kind => kind == typeof(ICommand) || (kind.IsGenericType && kind.GetGenericTypeDefinition() == typeof(ICommand<>)));
    }

    private static IEnumerable<Type> ValidatorsIn(RentarAssembly assembly)
    {
        return assembly.Load().GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IValidator).IsAssignableFrom(type));
    }

    /// <summary>
    /// The <c>TUseCase</c> of the <see cref="UseCaseValidator{TUseCase}"/> the validator derives from, or <c>null</c>.
    /// </summary>
    private static Type? ValidatedUseCaseOf(Type validator)
    {
        for (var type = validator.BaseType; type is not null; type = type.BaseType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(UseCaseValidator<>))
            {
                return type.GetGenericArguments()[0];
            }
        }

        return null;
    }

    internal static bool IsRegistered(Type service)
    {
        return ModuleServices.Value.Any(descriptor => descriptor.ServiceType == service);
    }

    /// <summary>
    /// Registers every module the way the host does, with the shared infrastructure, logging and environment the host
    /// adds. The contexts are never opened, but the host refuses to build one without a connection string, and the
    /// token options it validates must be set for the token use cases to resolve.
    /// </summary>
    private static IServiceCollection RegisterModules()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{DatabaseConnection.ConnectionStringName}"] = "Host=localhost;Database=rentar",
                ["TokenOptions:Issuer"] = "rentar-architecture-tests",
                ["TokenOptions:Audience"] = "rentar-architecture-tests",
                ["TokenOptions:AccessTokenExpiration"] = "10",
                ["TokenOptions:SecurityKey"] = new string('k', 64)
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment
        {
            ApplicationName = "Rentar.Api",
            EnvironmentName = Environments.Production,
            ContentRootPath = AppContext.BaseDirectory
        });
        services.AddLogging();
        services.AddSharedInfrastructure(configuration);

        var modules = RentarAssembly.All
            .Where(assembly => assembly is { IsModule: true, Layer: "Infrastructure" })
            .SelectMany(assembly => assembly.Load().GetTypes())
            .Where(type => typeof(IModule).IsAssignableFrom(type) && !type.IsAbstract)
            .Select(type => (IModule)Activator.CreateInstance(type)!);

        foreach (var module in modules)
        {
            module.AddServices(services, configuration);
        }

        services.AddUseCasePipeline();
        return services;
    }
}
