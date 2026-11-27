using Autofac;
using FluentValidation;
using Rentar.Shared.Application.Caching;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Application.Transactions;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Application.Validation;
using Rentar.Shared.Infrastructure.UseCases;
using System;
using System.Collections.Generic;
using System.Linq;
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

    extension(ContainerBuilder builder)
    {
        /// <summary>
        /// Registers every use case handler in a module's Application assembly, the assembly's validators, which
        /// <see cref="RegisterUseCasePipeline"/> runs before the handler, and its integration event handlers, the
        /// module's reactions to other modules' events.
        /// </summary>
        public void RegisterUseCases(Assembly applicationAssembly)
        {
            builder.RegisterAssemblyTypes(applicationAssembly)
                .Where(type => HandledInterfacesOf(type).Any())
                .As(HandledInterfacesOf)
                .SingleInstance();

            builder.RegisterAssemblyTypes(applicationAssembly)
                .AsClosedTypesOf(typeof(IValidator<>))
                .SingleInstance();

            // Event handlers only adapt an event to one of the module's use cases, whose own decorators run as usual.
            builder.RegisterAssemblyTypes(applicationAssembly)
                .AsClosedTypesOf(typeof(IIntegrationEventHandler<>))
                .SingleInstance();
        }

        /// <summary>
        /// Wraps every handler in what the attributes on its <c>HandleAsync</c> ask for, and in its use case's
        /// validation. Call it once for the whole container: each call adds one more set of wrappers around every
        /// handler of every module. Also registers the validator every paged query shares; Autofac only offers it for
        /// queries that satisfy its <see cref="Rentar.Shared.Application.Data.IPagedQuery"/> constraint.
        /// </summary>
        /// <remarks>
        /// Decorators wrap in the order they are registered, the first one closest to the handler. From the outside
        /// in: validation, so invalid input never opens a transaction, reads the cache or clears it; then the cache;
        /// then the transaction, so a cache is cleared only once the change it tells about has committed.
        /// </remarks>
        public void RegisterUseCasePipeline()
        {
            builder.RegisterGenericDecorator(typeof(TransactionalCommandHandler<>), typeof(ICommandHandler<>), HandlerAttributes.Has<TransactionalAttribute>);
            builder.RegisterGenericDecorator(typeof(TransactionalCommandHandler<,>), typeof(ICommandHandler<,>), HandlerAttributes.Has<TransactionalAttribute>);

            builder.RegisterGenericDecorator(typeof(CacheInvalidatingCommandHandler<>), typeof(ICommandHandler<>), HandlerAttributes.Has<InvalidatesCacheAttribute>);
            builder.RegisterGenericDecorator(typeof(CacheInvalidatingCommandHandler<,>), typeof(ICommandHandler<,>), HandlerAttributes.Has<InvalidatesCacheAttribute>);
            builder.RegisterGenericDecorator(typeof(CachingQueryHandler<,>), typeof(IQueryHandler<,>), HandlerAttributes.Has<CachedAttribute>);

            builder.RegisterGenericDecorator(typeof(ValidatingCommandHandler<>), typeof(ICommandHandler<>));
            builder.RegisterGenericDecorator(typeof(ValidatingCommandHandler<,>), typeof(ICommandHandler<,>));
            builder.RegisterGenericDecorator(typeof(ValidatingQueryHandler<,>), typeof(IQueryHandler<,>));

            builder.RegisterGeneric(typeof(PagedQueryValidator<>))
                .As(typeof(IValidator<>))
                .SingleInstance();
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
}
