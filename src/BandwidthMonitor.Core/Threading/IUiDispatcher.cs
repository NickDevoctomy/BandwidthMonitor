namespace BandwidthMonitor.Core.Threading;

/// <summary>
/// Queues work onto the tray app's UI thread.
/// </summary>
public interface IUiDispatcher
{
    /// <summary>Queues an action to run on the UI thread without waiting for it.</summary>
    /// <param name="action">The action to run.</param>
    void Post(Action action);
}
