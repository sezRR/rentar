using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rentar.Shared.Application.Security;
using Rentar.Shared.Infrastructure.Caching;
using Rentar.Shared.Infrastructure.Messaging;
using Rentar.Shared.Infrastructure.Security;

namespace Rentar.Shared.Infrastructure;

public static class SharedInfrastructureServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// The cache cached queries answer from, the current user, the clock modules read the time from, and the
        /// messaging modules publish and receive integration events through.
        /// </summary>
        public IServiceCollection AddSharedInfrastructure(IConfiguration configuration)
        {
            services.AddCaching(configuration);
            services.AddHttpContextAccessor();
            services.AddSingleton<ICurrentUser, HttpCurrentUser>();
            services.AddSingleton(TimeProvider.System);
            services.AddMessaging();

            return services;
        }
    }
}
