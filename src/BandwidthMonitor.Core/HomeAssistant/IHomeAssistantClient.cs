using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.HomeAssistant;

/// <summary>
/// Sends results to Home Assistant.
/// </summary>
public interface IHomeAssistantClient
{
    /// <summary>Sets the download and upload <c>input_number</c> entities.</summary>
    /// <param name="settings">The URL and entity IDs.</param>
    /// <param name="token">The long-lived access token.</param>
    /// <param name="downloadMbps">The download speed.</param>
    /// <param name="uploadMbps">The upload speed.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>A task that completes when both entities are set.</returns>
    /// <exception cref="HttpRequestException">Home Assistant could not be reached or refused a request.</exception>
    Task UpdateAsync(MonitorSettings settings, string token, double downloadMbps, double uploadMbps, CancellationToken cancellationToken);
}
