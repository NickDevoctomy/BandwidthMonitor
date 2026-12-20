namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// Runs a test every <see cref="Settings.MonitorSettings.IntervalMinutes"/>, and on request.
/// </summary>
public interface IMonitorScheduler
{
    /// <summary>Runs the schedule until <paramref name="stoppingToken"/> is cancelled.</summary>
    /// <param name="stoppingToken">Stops the schedule.</param>
    /// <returns>A task that completes when the schedule stops.</returns>
    Task RunAsync(CancellationToken stoppingToken);

    /// <summary>Asks for a test now.</summary>
    /// <returns><see langword="false"/> if a test is already running.</returns>
    bool RequestRun();
}
