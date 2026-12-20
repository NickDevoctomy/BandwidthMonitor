using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Core.SpeedTest;
using Microsoft.Extensions.Logging;

namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// Default <see cref="ITestCycle"/>.
/// </summary>
public sealed partial class TestCycle : ITestCycle
{
    private readonly ISettingsProvider _settings;
    private readonly IMonitorState _state;
    private readonly ISpeedTestRunner _runner;
    private readonly IHomeAssistantClient _homeAssistant;
    private readonly ITokenStore _tokens;
    private readonly ILogger<TestCycle> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestCycle"/> class.
    /// </summary>
    /// <param name="settings">The current settings.</param>
    /// <param name="state">Where results are recorded.</param>
    /// <param name="runner">Runs the speed test.</param>
    /// <param name="homeAssistant">Sends results to Home Assistant.</param>
    /// <param name="tokens">The service's copy of the Home Assistant token.</param>
    /// <param name="logger">The logger.</param>
    public TestCycle(
        ISettingsProvider settings,
        IMonitorState state,
        ISpeedTestRunner runner,
        IHomeAssistantClient homeAssistant,
        ITokenStore tokens,
        ILogger<TestCycle> logger)
    {
        _settings = settings;
        _state = state;
        _runner = runner;
        _homeAssistant = homeAssistant;
        _tokens = tokens;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var settings = _settings.Current;
        _state.TestRunning = true;
        _state.SetNextTest(null);
        LogRunning();
        try
        {
            var result = await _runner.RunAsync(settings, cancellationToken).ConfigureAwait(false);
            _state.RecordSuccess(result);
            LogResult(result.DownloadMbps, result.UploadMbps, result.PingMs, result.Server);
            await UpdateHomeAssistantAsync(settings, result, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogCancelled();
        }
        catch (SpeedTestException ex)
        {
            _state.RecordFailure(ex.Message);
            LogFailed(ex.Message);
        }
        finally
        {
            _state.TestRunning = false;
        }
    }

    private async Task UpdateHomeAssistantAsync(MonitorSettings settings, SpeedTestResult result, CancellationToken cancellationToken)
    {
        var token = ReadToken();
        if (string.IsNullOrWhiteSpace(settings.HomeAssistantUrl) || string.IsNullOrWhiteSpace(token))
        {
            _state.SetHomeAssistantError(null);
            LogNotConfigured();
            return;
        }

        try
        {
            await _homeAssistant.UpdateAsync(settings, token, result.DownloadMbps, result.UploadMbps, cancellationToken).ConfigureAwait(false);
            _state.SetHomeAssistantError(null);
            LogUpdated();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _state.SetHomeAssistantError(ex.Message);
            LogUpdateFailed(ex.Message);
        }
    }

    private string? ReadToken()
    {
        try
        {
            return _tokens.Read();
        }
#pragma warning disable CA1031 // A Credential Manager failure must not stop the test cycle; it is logged.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogTokenReadFailed(ex);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Running speed test")]
    private partial void LogRunning();

    [LoggerMessage(Level = LogLevel.Information, Message = "Speed test: download {Download} Mbps, upload {Upload} Mbps, ping {Ping} ms, server {Server}")]
    private partial void LogResult(double download, double upload, double? ping, string? server);

    [LoggerMessage(Level = LogLevel.Information, Message = "Speed test cancelled: the service is stopping")]
    private partial void LogCancelled();

    [LoggerMessage(Level = LogLevel.Error, Message = "Speed test failed: {Error}")]
    private partial void LogFailed(string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Home Assistant URL or token not set; not sending the result")]
    private partial void LogNotConfigured();

    [LoggerMessage(Level = LogLevel.Information, Message = "Updated Home Assistant entities")]
    private partial void LogUpdated();

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to update Home Assistant: {Error}")]
    private partial void LogUpdateFailed(string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not read the Home Assistant token from Credential Manager")]
    private partial void LogTokenReadFailed(Exception exception);
}
