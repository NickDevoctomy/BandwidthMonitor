namespace BandwidthMonitor.Core.Hosting;

/// <summary>
/// A tray app service that begins work when the application starts.
/// </summary>
public interface IStartable
{
    /// <summary>Starts the service. Called once, on the UI thread.</summary>
    void Start();
}
