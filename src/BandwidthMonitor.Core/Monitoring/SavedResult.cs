namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// The last successful result, kept across restarts.
/// </summary>
/// <param name="LastTestTime">When the test started.</param>
/// <param name="DownloadMbps">The download speed.</param>
/// <param name="UploadMbps">The upload speed.</param>
public sealed record SavedResult(DateTimeOffset LastTestTime, double DownloadMbps, double UploadMbps);
