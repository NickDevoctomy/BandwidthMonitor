using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.SpeedTest;

/// <summary>
/// Runs one speed test.
/// </summary>
public interface ISpeedTestRunner
{
    /// <summary>Runs the speedtest CLI and reads its result.</summary>
    /// <param name="settings">Which program to run, and how long to allow.</param>
    /// <param name="cancellationToken">Stops the test when the service stops.</param>
    /// <returns>The result.</returns>
    /// <exception cref="SpeedTestException">The test could not run or failed.</exception>
    Task<SpeedTestResult> RunAsync(MonitorSettings settings, CancellationToken cancellationToken);
}
