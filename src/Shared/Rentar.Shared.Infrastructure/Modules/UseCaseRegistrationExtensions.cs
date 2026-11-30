using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Rentar.Shared.Application.Behaviors;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Application.Validation;
using System.Reflection;

namespace Rentar.Shared.Infrastructure.Modules;

public static class UseCaseRegistrationExtensions
{
    private static readonly Type[] HandlerInterfaces =
    [
        typeof(ICommandHandler<>),
        typeof(ICommandHandler<,>),
        typeof(IQueryHandler<,>)
    ];

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers every use case handler in a module's Application assembly, the assembly's validators, which
        /// <see cref="AddUseCasePipeline(IServiceCollection)"/> runs before the handler, and its integration event
        /// handlers, the module's reactions to other modules' events.
        /// </summary>
        /// <remarks>
        /// Handlers live as long as the scope they run in, like the repositories and the module context they use.
        /// Validators hold no state and are shared. Event handlers are also registered as themselves, so the dispatcher
        /// can resolve each one in a scope of its own.
        /// </remarks>
        public IServiceCollection AddUseCases(Assembly applicationAssembly)
        {
            return services.Scan(scan => scan.FromAssemblies(applicationAssembly)
                .AddClasses(classes => classes.Where(type => HandledInterfacesOf(type).Any()), publicOnly: false)
                    .As(HandledInterfacesOf)
                    .WithScopedLifetime()
                .AddClasses(classes => classes.AssignableTo(typeof(IValidator<>)), publicOnly: false)
                    .As(ValidatedInterfacesOf)
                    .WithSingletonLifetime()
                .AddClasses(classes => classes.AssignableTo(typeof(IIntegrationEventHandler<>)), publicOnly: false)
                    .AsSelfWithInterfaces(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
                    .WithScopedLifetime());
        }

        /// <summary>
        /// Registers <see cref="ISender"/> and the behaviors every use case runs in. Call it once, after every module
        /// has added its use cases.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The list reads outermost first, the order a use case passes through it: validation, so invalid input never
        /// reads the cache, clears it or opens a transaction; then the cache; then the transaction, so a cache is
        /// cleared only once the change it tells about has committed.
        /// </para>
        /// <para>
        /// The cache behaviors are constrained to <see cref="Rentar.Shared.Application.Caching.ICachedQuery"/> and
        /// <see cref="Rentar.Shared.Application.Caching.IInvalidatesCache"/>, and run only for the use cases that
        /// implement them: a query without the marker is only validated, and a command without it is validated and run
        /// in its transaction.
        /// </para>
        /// </remarks>
        public IServiceCollection AddUseCasePipeline()
        {
            return services.AddUseCasePipeline(pipeline => pipeline
                .Add(typeof(ValidationBehavior<,>))
                .AddForQueries(typeof(QueryCachingBehavior<,>))
                .AddForCommands(typeof(CacheInvalidationBehavior<,>))
                .AddForCommands(typeof(TransactionBehavior<,>)));
        }

        /// <summary>
        /// Registers <see cref="ISender"/> and the behaviors <paramref name="configure"/> lists, outermost first, each
        /// under the kinds of use case it is added for. Also registers the validator every paged query shares; it only
        /// applies to queries that satisfy its <see cref="Rentar.Shared.Application.Data.IPagedQuery"/> constraint.
        /// </summary>
        /// <remarks>
        /// Each behavior is a keyed open generic <see cref="IUseCaseBehavior{TUseCase, TResult}"/>, keyed by
        /// <see cref="UseCaseKind"/>. The container hands the sender a kind's behaviors in the order they were added,
        /// and leaves out one whose constraints the use case does not satisfy.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The pipeline is already registered: every behavior would run
        /// twice.</exception>
        public IServiceCollection AddUseCasePipeline(Action<UseCasePipelineBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            if (services.Any(descriptor => descriptor.ServiceType == typeof(ISender)))
            {
                throw new InvalidOperationException("The use case pipeline is already registered; registering it again would run every behavior twice.");
            }

            var pipeline = new UseCasePipelineBuilder();
            configure(pipeline);

            foreach (var (behavior, kinds) in pipeline.Steps)
            {
                foreach (var kind in kinds)
                {
                    services.AddKeyedScoped(typeof(IUseCaseBehavior<,>), kind, behavior);
                }
            }

            services.AddSingleton(typeof(IValidator<>), typeof(PagedQueryValidator<>));
            services.AddScoped<ISender, UseCaseSender>();

            return services;
        }
    }

    /// <summary>
    /// The closed handler interfaces a type implements, e.g. <c>IQueryHandler&lt;GetBrandsQuery, List&lt;Brand&gt;&gt;</c>.
    /// </summary>
    public static IEnumerable<Type> HandledInterfacesOf(Type type)
    {
        return type.GetInterfaces()
            .Where(i => i.IsGenericType && HandlerInterfaces.Contains(i.GetGenericTypeDefinition()));
    }

    /// <summary>
    /// The <c>IValidator&lt;T&gt;</c> a validator implements, leaving out the non-generic <c>IValidator</c> and the
    /// <c>IEnumerable&lt;IValidationRule&gt;</c> that <c>AbstractValidator</c> also implements.
    /// </summary>
    private static IEnumerable<Type> ValidatedInterfacesOf(Type type)
    {
        return type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>));
    }
}
