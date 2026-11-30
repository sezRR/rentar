using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Rentar.Shared.Presentation.Errors;

public static class ErrorHandlingExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers ASP.NET Core's problem details and <see cref="ApiExceptionHandler"/>.
        /// </summary>
        public IServiceCollection AddApiErrorHandling()
        {
            services.AddProblemDetails();
            services.AddExceptionHandler<ApiExceptionHandler>();
            return services;
        }
    }

    extension(IApplicationBuilder app)
    {
        /// <summary>
        /// Adds the exception handler middleware, which hands every exception to <see cref="ApiExceptionHandler"/>.
        /// </summary>
        public IApplicationBuilder UseApiErrorHandling()
        {
            return app.UseExceptionHandler();
        }
    }
}
