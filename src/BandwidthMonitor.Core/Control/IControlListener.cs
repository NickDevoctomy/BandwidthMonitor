namespace BandwidthMonitor.Core.Control;

/// <summary>
/// Accepts connections to the service's control pipe.
/// </summary>
public interface IControlListener
{
    /// <summary>Waits for the next client.</summary>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The connection.</returns>
    Task<IControlConnection> AcceptAsync(CancellationToken cancellationToken);
}
