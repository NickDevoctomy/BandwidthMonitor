namespace BandwidthMonitor.Core.Control;

/// <summary>
/// Answers one control pipe request.
/// </summary>
public interface IControlRequestHandler
{
    /// <summary>Handles a request line and returns the response line.</summary>
    /// <param name="requestLine">The request, as JSON.</param>
    /// <param name="callerIsAdministrator">Whether the caller may change settings and the token.</param>
    /// <returns>The response, as JSON.</returns>
    string Handle(string requestLine, bool callerIsAdministrator);
}
