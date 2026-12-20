using BandwidthMonitor.Core.Monitoring;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// Gives the service the token from the user's Credential Manager.
/// </summary>
public interface ITokenSynchronizer
{
    /// <summary>
    /// Sends the user's token to the service once per service start, if the user has one and may change settings.
    /// </summary>
    /// <param name="status">The service's latest status.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes when the token has been sent, or there was nothing to do.</returns>
    Task SyncAsync(MonitorStatus status, CancellationToken cancellationToken);
}
