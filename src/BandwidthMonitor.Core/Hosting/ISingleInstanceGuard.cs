namespace BandwidthMonitor.Core.Hosting;

/// <summary>
/// Makes sure only one copy of the tray app runs per user session.
/// </summary>
public interface ISingleInstanceGuard : IDisposable
{
    /// <summary>Tries to become the running instance.</summary>
    /// <returns><see langword="true"/> if no other instance is running.</returns>
    bool TryAcquire();
}
