using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rentar.Shared.Application.Events;
using Rentar.Shared.Infrastructure.Persistence;
using System.Reflection;

namespace Rentar.Shared.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// The outbox publisher use cases publish through, the in-memory event bus, and the background delivery. Each module
        /// adds its own outbox and inbox with <see cref="AddModuleMessaging{TContext}"/>.
        /// </summary>
        public IServiceCollection AddMessaging()
        {
            services.AddOptions<OutboxOptions>().BindConfiguration(OutboxOptions.SectionName);

            services.AddSingleton<IntegrationEventSerializer>();
            services.AddSingleton<OutboxSignal>();
            services.AddScoped<IEventPublisher, OutboxEventPublisher>();
            services.AddSingleton<IntegrationEventDispatcher>();
            services.AddSingleton<IEventBus, InMemoryEventBus>();
            services.AddSingleton<OutboxProcessor>();
            services.AddHostedService<OutboxBackgroundService>();

            return services;
        }

        /// <summary>
        /// Gives the module an outbox and an inbox in its context's schema; the context maps them with
        /// <see cref="MessagingModelBuilderExtensions.MapMessaging"/>. The events declared in
        /// <paramref name="contractsAssembly"/> go to this outbox, and the event handlers in
        /// <paramref name="applicationAssembly"/> record what they handled in this inbox.
        /// </summary>
        /// <remarks>
        /// One store per scope, over the module's context and unit of work for that scope. Keyed by both assemblies, so
        /// the publisher finds it by an event's type and the dispatcher by a handler's, without building every module's.
        /// </remarks>
        public IServiceCollection AddModuleMessaging<TContext>(
            Assembly contractsAssembly,
            Assembly applicationAssembly) where TContext : DbContext
        {
            services.AddSingleton(new MessagingModule(contractsAssembly, applicationAssembly));
            services.AddScoped<ModuleMessageStore<TContext>>(serviceProvider => new ModuleMessageStore<TContext>(
                serviceProvider.GetRequiredService<TContext>(),
                serviceProvider.GetRequiredService<ModuleUnitOfWork<TContext>>(),
                contractsAssembly,
                applicationAssembly));
            services.AddScoped<IModuleMessageStore>(serviceProvider => serviceProvider.GetRequiredService<ModuleMessageStore<TContext>>());
            services.AddKeyedScoped<IModuleMessageStore>(contractsAssembly, (serviceProvider, _) =>
                serviceProvider.GetRequiredService<ModuleMessageStore<TContext>>());
            services.AddKeyedScoped<IModuleMessageStore>(applicationAssembly, (serviceProvider, _) =>
                serviceProvider.GetRequiredService<ModuleMessageStore<TContext>>());

            return services;
        }
    }
}
