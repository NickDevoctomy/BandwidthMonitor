namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// One scheduled run: the speed test, then Home Assistant.
/// </summary>
public interface ITestCycle
{
    /// <summary>Runs a test, records the outcome and sends the result to Home Assistant.</summary>
    /// <param name="cancellationToken">Stops the test when the service stops.</param>
    /// <returns>A task that completes when the cycle has finished. It does not fault.</returns>
    Task RunAsync(CancellationToken cancellationToken);
}
