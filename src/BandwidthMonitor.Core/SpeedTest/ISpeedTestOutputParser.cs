namespace BandwidthMonitor.Core.SpeedTest;

/// <summary>
/// Reads the Ookla speedtest CLI's <c>--format=json</c> output.
/// </summary>
public interface ISpeedTestOutputParser
{
    /// <summary>Finds the result line (<c>"type":"result"</c>) and reads it.</summary>
    /// <param name="output">Standard output.</param>
    /// <param name="started">When the test started.</param>
    /// <returns>The result, or <see langword="null"/> if there is no readable result line.</returns>
    SpeedTestResult? ParseResult(string output, DateTimeOffset started);

    /// <summary>Finds the first error log line (<c>"level":"error"</c>) and returns its message.</summary>
    /// <param name="output">Standard output or standard error.</param>
    /// <returns>The message, or <see langword="null"/> if there is none.</returns>
    string? FindError(string output);
}
