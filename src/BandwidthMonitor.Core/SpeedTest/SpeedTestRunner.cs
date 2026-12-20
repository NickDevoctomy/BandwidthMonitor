using System.Globalization;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.SpeedTest;

/// <summary>
/// Default <see cref="ISpeedTestRunner"/>: runs the Ookla CLI with <c>--format=json</c>.
/// </summary>
public sealed class SpeedTestRunner : ISpeedTestRunner
{
    private const int MaxMessageLength = 300;

    private readonly IProcessRunner _processRunner;
    private readonly ISpeedTestOutputParser _parser;
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeedTestRunner"/> class.
    /// </summary>
    /// <param name="processRunner">Runs the CLI.</param>
    /// <param name="parser">Reads its output.</param>
    /// <param name="time">The clock.</param>
    public SpeedTestRunner(IProcessRunner processRunner, ISpeedTestOutputParser parser, TimeProvider time)
    {
        _processRunner = processRunner;
        _parser = parser;
        _time = time;
    }

    /// <inheritdoc />
    public async Task<SpeedTestResult> RunAsync(MonitorSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        List<string> arguments = ["--format=json"];
        if (settings.AcceptSpeedtestLicense)
        {
            arguments.Add("--accept-license");
            arguments.Add("--accept-gdpr");
        }

        var started = _time.GetLocalNow();
        ProcessResult result;
        try
        {
            result = await _processRunner.RunAsync(
                settings.SpeedtestPath,
                arguments,
                TimeSpan.FromSeconds(settings.SpeedtestTimeoutSeconds),
                cancellationToken).ConfigureAwait(false);
        }
        catch (ProcessStartException ex)
        {
            throw new SpeedTestException(
                $"Could not run '{settings.SpeedtestPath}': {ex.Message} Make sure the Ookla speedtest CLI is installed, " +
                "and set its full path in Settings: the service does not see your user PATH.",
                ex);
        }
        catch (TimeoutException ex)
        {
            throw new SpeedTestException(
                string.Create(CultureInfo.CurrentCulture, $"The speed test did not finish within {settings.SpeedtestTimeoutSeconds} seconds."),
                ex);
        }

        if (result.ExitCode == 0 && _parser.ParseResult(result.StandardOutput, started) is { } parsed)
        {
            return parsed;
        }

        var message = _parser.FindError(result.StandardError)
            ?? _parser.FindError(result.StandardOutput)
            ?? Shorten(result.StandardError)
            ?? Shorten(result.StandardOutput)
            ?? "no output";
        throw new SpeedTestException(string.Create(CultureInfo.CurrentCulture, $"speedtest exited with code {result.ExitCode}: {message}"));
    }

    private static string? Shorten(string text)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length > MaxMessageLength ? string.Concat(text.AsSpan(0, MaxMessageLength), "...") : text;
    }
}
