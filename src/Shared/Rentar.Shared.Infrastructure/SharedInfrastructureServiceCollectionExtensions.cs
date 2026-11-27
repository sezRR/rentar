using Microsoft.Extensions.DependencyInjection;
using Rentar.Shared.Application.Security;
using Rentar.Shared.Infrastructure.Messaging;
using Rentar.Shared.Infrastructure.Security;
using System;

namespace Rentar.Shared.Infrastructure;

public static class SharedInfrastructureServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// The cache cached queries answer from, the current user, the clock modules read the time from, and the
        /// messaging modules publish and receive integration events through.
        /// </summary>
        public IServiceCollection AddSharedInfrastructure()
        {
            // In memory only (no distributed L2 is registered), so each host instance caches on its own.
            services.AddHybridCache();
            services.AddHttpContextAccessor();
            services.AddSingleton<ICurrentUser, HttpCurrentUser>();
            services.AddSingleton(TimeProvider.System);
            services.AddMessaging();

            return services;
        }
    }
}
