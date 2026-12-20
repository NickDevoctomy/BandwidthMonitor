using Microsoft.Extensions.DependencyInjection;

namespace BandwidthMonitor.Core.Hosting;

/// <summary>
/// A group of related service registrations.
/// </summary>
public interface IServiceModule
{
    /// <summary>Adds this module's services.</summary>
    /// <param name="services">The service collection.</param>
    void Register(IServiceCollection services);
}
