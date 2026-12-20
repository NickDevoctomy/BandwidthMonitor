namespace BandwidthMonitor.Core.Native;

/// <summary>
/// Queries, starts and stops the Bandwidth Monitor Windows service.
/// </summary>
public interface IServiceManager
{
    /// <summary>Gets the service's current state.</summary>
    /// <returns>The state.</returns>
    ServiceState Query();

    /// <summary>Starts the service and waits until it is running.</summary>
    /// <returns>A task that completes when the service is running.</returns>
    Task StartAsync();

    /// <summary>Stops the service and waits until it has stopped.</summary>
    /// <returns>A task that completes when the service has stopped.</returns>
    Task StopAsync();
}
