namespace BandwidthMonitor.Core.Hosting;

/// <summary>
/// Starts every registered <see cref="IStartable"/>.
/// </summary>
public interface IApplicationStarter
{
    /// <summary>Starts all services, in registration order. Call on the UI thread.</summary>
    void StartAll();
}
