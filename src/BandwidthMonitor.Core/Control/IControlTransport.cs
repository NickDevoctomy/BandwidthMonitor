namespace BandwidthMonitor.Core.Control;

/// <summary>
/// The tray app's end of the control pipe.
/// </summary>
public interface IControlTransport
{
    /// <summary>Connects, sends one request line and reads the response line.</summary>
    /// <param name="requestLine">The request, as JSON.</param>
    /// <param name="timeout">How long to allow for the whole exchange.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The response, as JSON.</returns>
    /// <exception cref="IOException">The service is not listening or closed the connection.</exception>
    /// <exception cref="TimeoutException">The exchange took longer than <paramref name="timeout"/>.</exception>
    Task<string> SendAsync(string requestLine, TimeSpan timeout, CancellationToken cancellationToken);
}
