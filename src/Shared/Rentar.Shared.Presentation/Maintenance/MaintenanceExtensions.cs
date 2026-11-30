using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Rentar.Shared.Presentation.Maintenance;

public static class MaintenanceExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>Binds and validates the maintenance schedule; configuration reloads apply to later requests.</summary>
        public IServiceCollection AddApiMaintenance()
        {
            services.AddOptions<MaintenanceOptions>()
                .BindConfiguration(MaintenanceOptions.SectionName)
                .Validate(options => options.StartTime != options.EndTime, "Maintenance start and end times must differ.")
                .ValidateOnStart();
            return services;
        }
    }

    extension(IApplicationBuilder app)
    {
        /// <summary>Gates every versioned API endpoint. Place after routing and CORS, before authentication.</summary>
        public IApplicationBuilder UseApiMaintenance()
        {
            return app.UseMiddleware<MaintenanceMiddleware>();
        }
    }
}
