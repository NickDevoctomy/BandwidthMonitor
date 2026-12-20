namespace BandwidthMonitor.Core.Native;

/// <summary>
/// Runs a console program and collects its output.
/// </summary>
public interface IProcessRunner
{
    /// <summary>Runs <paramref name="fileName"/> and waits for it to exit.</summary>
    /// <param name="fileName">The program, as a full path or a name looked up on the PATH.</param>
    /// <param name="arguments">The arguments, each passed as one argument.</param>
    /// <param name="timeout">How long to wait before stopping the program.</param>
    /// <param name="cancellationToken">Stops the program early.</param>
    /// <returns>The exit code and output.</returns>
    /// <exception cref="ProcessStartException">The program could not be started.</exception>
    /// <exception cref="TimeoutException">The program did not exit in time and was stopped.</exception>
    Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken);
}
