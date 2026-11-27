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
        /// <see cref="AddUseCasePipeline"/> runs before the handler, and its integration event handlers, the module's
        /// reactions to other modules' events.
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
        /// Wraps every handler in the behaviors its use case asks for. Call it once, after every module has added its
        /// use cases: it wraps what is registered by then, and each call adds one more set of wrappers. Also registers
        /// the validator every paged query shares; it only applies to queries that satisfy its
        /// <see cref="Rentar.Shared.Application.Data.IPagedQuery"/> constraint.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Each call to <c>Decorate</c> wraps what is there, so the last one registered ends up outermost. From the
        /// outside in: validation, so invalid input never opens a transaction, reads the cache or clears it; then the
        /// cache; then the transaction, so a cache is cleared only once the change it tells about has committed.
        /// </para>
        /// <para>
        /// The cache behaviors are constrained to <see cref="Rentar.Shared.Application.Caching.ICachedQuery"/> and
        /// <see cref="Rentar.Shared.Application.Caching.IInvalidatesCache"/>; Scrutor leaves out every handler whose use
        /// case does not satisfy the constraint.
        /// </para>
        /// </remarks>
        public IServiceCollection AddUseCasePipeline()
        {
            services.TryDecorate(typeof(ICommandHandler<>), typeof(CommandTransactionBehavior<>));
            services.TryDecorate(typeof(ICommandHandler<,>), typeof(CommandTransactionBehavior<,>));

            services.TryDecorate(typeof(ICommandHandler<>), typeof(CommandCacheInvalidationBehavior<>));
            services.TryDecorate(typeof(ICommandHandler<,>), typeof(CommandCacheInvalidationBehavior<,>));
            services.TryDecorate(typeof(IQueryHandler<,>), typeof(QueryCachingBehavior<,>));

            services.TryDecorate(typeof(ICommandHandler<>), typeof(CommandValidationBehavior<>));
            services.TryDecorate(typeof(ICommandHandler<,>), typeof(CommandValidationBehavior<,>));
            services.TryDecorate(typeof(IQueryHandler<,>), typeof(QueryValidationBehavior<,>));

            services.AddSingleton(typeof(IValidator<>), typeof(PagedQueryValidator<>));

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
