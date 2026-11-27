using Autofac;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Rentar.Modules.Identity.Application;
using Rentar.Modules.Identity.Application.Common.Interfaces;
using Rentar.Modules.Identity.Application.Users.Queries;
using Rentar.Modules.Identity.Contracts;
using Rentar.Modules.Identity.Infrastructure.Persistence;
using Rentar.Modules.Identity.Infrastructure.Security;
using Rentar.Shared.Infrastructure.Messaging;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Infrastructure.Persistence;
using Rentar.Shared.Infrastructure.Persistence.Seeding;
using Rentar.Shared.Presentation.Endpoints;

namespace Rentar.Modules.Identity.Infrastructure;

/// <summary>
/// Users, operation claims and authentication. Issues the JWTs every other module's endpoints are protected by.
/// </summary>
public sealed class IdentityModule : IModule
{
    public string Name => "Identity";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<IdentityDbContext>(IdentityDbContext.Schema);
        services.AddTransient<IDevelopmentDataSeeder, IdentityDevelopmentDataSeeder>();
        services.AddModuleMessaging<IdentityDbContext>(typeof(IIdentityModuleApi).Assembly, typeof(IdentityModuleApi).Assembly);
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddSingleton<IPasswordHasher>(new Pbkdf2PasswordHasher());

        services.AddOptions<TokenOptions>()
            .BindConfiguration(TokenOptions.SectionName)
            .Validate(options => !string.IsNullOrWhiteSpace(options.Issuer) && !string.IsNullOrWhiteSpace(options.Audience),
                "TokenOptions:Issuer and TokenOptions:Audience are required.")
            .Validate(options => options.AccessTokenExpiration > 0, "TokenOptions:AccessTokenExpiration must be a positive number of minutes.")
            .Validate(options => TokenOptions.IsStrongEnough(options.SecurityKey),
                $"TokenOptions:SecurityKey must be at least {TokenOptions.MinSecurityKeyBytes} bytes. Outside Development, set it " +
                "through the TokenOptions__SecurityKey environment variable or a secret store, never in appsettings.json.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<TokenOptions>>((options, tokenOptions) =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateAudience = true,
                    ValidateIssuer = true,
                    ValidateLifetime = true,
                    ValidIssuer = tokenOptions.Value.Issuer,
                    ValidAudience = tokenOptions.Value.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = SecurityKeyHelper.CreateSecurityKey(tokenOptions.Value.SecurityKey)
                };
            });
    }

    public void ConfigureContainer(ContainerBuilder builder)
    {
        builder.RegisterType<UserRepository>().As<IUserRepository>().SingleInstance();
        builder.RegisterType<JwtHelper>().As<ITokenHelper>().SingleInstance();
        builder.RegisterType<IdentityModuleApi>().As<IIdentityModuleApi>().SingleInstance();

        builder.RegisterUseCases(typeof(GetUsersQuery).Assembly);
    }
}
