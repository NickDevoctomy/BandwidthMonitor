namespace BandwidthMonitor.Core.Native;

/// <summary>
/// The Windows service's state, as the tray app sees it.
/// </summary>
public enum ServiceState
{
    /// <summary>The service is not installed.</summary>
    NotInstalled,

    /// <summary>The service is stopped.</summary>
    Stopped,

    /// <summary>The service is starting.</summary>
    Starting,

    /// <summary>The service is running.</summary>
    Running,

    /// <summary>The service is stopping.</summary>
    Stopping,
}
