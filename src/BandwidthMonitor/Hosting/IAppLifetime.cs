namespace BandwidthMonitor.Hosting;

/// <summary>
/// Controls the tray app's lifetime.
/// </summary>
public interface IAppLifetime
{
    /// <summary>Exits the tray app. The service keeps running.</summary>
    void Shutdown();
}
