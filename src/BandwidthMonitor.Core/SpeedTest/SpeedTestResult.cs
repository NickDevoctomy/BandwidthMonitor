namespace BandwidthMonitor.Core.SpeedTest;

/// <summary>
/// One successful speed test.
/// </summary>
/// <param name="Time">When the test started.</param>
/// <param name="DownloadMbps">Download speed in megabits (10^6 bits) per second, to two decimals.</param>
/// <param name="UploadMbps">Upload speed in megabits per second, to two decimals.</param>
/// <param name="PingMs">Latency in milliseconds, if reported.</param>
/// <param name="Server">The test server's name, if reported.</param>
public sealed record SpeedTestResult(DateTimeOffset Time, double DownloadMbps, double UploadMbps, double? PingMs, string? Server);
