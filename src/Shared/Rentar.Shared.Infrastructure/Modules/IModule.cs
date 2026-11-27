using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Rentar.Shared.Infrastructure.Modules;

/// <summary>
/// The single entry point a module offers the host. Everything else in a module stays behind it.
/// </summary>
public interface IModule
{
    string Name { get; }

    /// <summary>
    /// Everything the module registers: its context and unit of work, messaging, options, endpoints, repositories,
    /// module API and use cases. The host wraps the use cases in their behaviors once every module is added.
    /// </summary>
    void AddServices(IServiceCollection services, IConfiguration configuration);
}
