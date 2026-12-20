using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// Sends commands to the service. Never throws for an unreachable service: the response says what went wrong.
/// </summary>
public interface IControlClient
{
    /// <summary>Gets the status.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response.</returns>
    Task<PipeResponse> GetStatusAsync(CancellationToken cancellationToken);

    /// <summary>Starts a test now.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response.</returns>
    Task<PipeResponse> RunNowAsync(CancellationToken cancellationToken);

    /// <summary>Gets the settings.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response.</returns>
    Task<PipeResponse> GetSettingsAsync(CancellationToken cancellationToken);

    /// <summary>Saves new settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response.</returns>
    Task<PipeResponse> SaveSettingsAsync(MonitorSettings settings, CancellationToken cancellationToken);

    /// <summary>Stores the service's copy of the token, or clears it.</summary>
    /// <param name="token">The token; empty clears it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response.</returns>
    Task<PipeResponse> SetTokenAsync(string token, CancellationToken cancellationToken);
}
