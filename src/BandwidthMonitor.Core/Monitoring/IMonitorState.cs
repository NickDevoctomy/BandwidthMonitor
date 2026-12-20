using BandwidthMonitor.Core.SpeedTest;

namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// Results and progress, shared by the scheduler and the control pipe. Safe to use from any thread.
/// </summary>
public interface IMonitorState
{
    /// <summary>Gets or sets a value indicating whether a test is running.</summary>
    bool TestRunning { get; set; }

    /// <summary>Gets a copy of the current state.</summary>
    /// <returns>The state.</returns>
    MonitorStatus Snapshot();

    /// <summary>Records when the next test is due.</summary>
    /// <param name="nextTest">The time, or <see langword="null"/> while a test runs.</param>
    void SetNextTest(DateTimeOffset? nextTest);

    /// <summary>Records a successful test and saves it.</summary>
    /// <param name="result">The result.</param>
    void RecordSuccess(SpeedTestResult result);

    /// <summary>Records a failed test.</summary>
    /// <param name="reason">Why it failed.</param>
    void RecordFailure(string reason);

    /// <summary>Records the outcome of the last Home Assistant update.</summary>
    /// <param name="reason">Why it failed, or <see langword="null"/> when it worked or was not attempted.</param>
    void SetHomeAssistantError(string? reason);
}
