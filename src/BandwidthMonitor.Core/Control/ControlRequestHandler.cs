using System.Text.Json;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using Microsoft.Extensions.Logging;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// Default <see cref="IControlRequestHandler"/>. Anyone who can open the pipe may read the status and settings and
/// start a test; only administrators may change settings or the token, because the service runs the configured
/// program as LocalSystem.
/// </summary>
public sealed partial class ControlRequestHandler : IControlRequestHandler
{
    /// <summary>The longest request accepted, in characters.</summary>
    public const int MaxRequestLength = 64 * 1024;

    private const string AdministratorsOnly = "Only an administrator can change the service's settings.";

    private readonly ISettingsProvider _settings;
    private readonly IMonitorState _state;
    private readonly IMonitorScheduler _scheduler;
    private readonly ITokenStore _tokens;
    private readonly JsonSerializerOptions _json;
    private readonly ILogger<ControlRequestHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ControlRequestHandler"/> class.
    /// </summary>
    /// <param name="settings">The current settings.</param>
    /// <param name="state">The current results.</param>
    /// <param name="scheduler">Starts tests on request.</param>
    /// <param name="tokens">The service's copy of the Home Assistant token.</param>
    /// <param name="json">The pipe's JSON options.</param>
    /// <param name="logger">The logger.</param>
    public ControlRequestHandler(
        ISettingsProvider settings,
        IMonitorState state,
        IMonitorScheduler scheduler,
        ITokenStore tokens,
        ControlJson json,
        ILogger<ControlRequestHandler> logger)
    {
        ArgumentNullException.ThrowIfNull(json);

        _settings = settings;
        _state = state;
        _scheduler = scheduler;
        _tokens = tokens;
        _json = json.Options;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Handle(string requestLine, bool callerIsAdministrator)
    {
        ArgumentNullException.ThrowIfNull(requestLine);

        PipeResponse response;
        if (requestLine.Length > MaxRequestLength)
        {
            response = PipeResponse.Fail("The request is too large.");
        }
        else
        {
            PipeRequest? request;
            try
            {
                request = JsonSerializer.Deserialize<PipeRequest>(requestLine, _json);
            }
            catch (JsonException)
            {
                request = null;
            }

            response = request is null ? PipeResponse.Fail("The request is not valid.") : Dispatch(request, callerIsAdministrator);
        }

        return JsonSerializer.Serialize(response, _json);
    }

    private PipeResponse Dispatch(PipeRequest request, bool isAdministrator) => request.Command switch
    {
        ControlCommand.Status => Success(isAdministrator),
        ControlCommand.RunNow => RunNow(isAdministrator),
        ControlCommand.GetSettings => Success(isAdministrator, _settings.Current),
        ControlCommand.SaveSettings => SaveSettings(request.Settings, isAdministrator),
        ControlCommand.SetToken => SetToken(request.Token, isAdministrator),
        _ => PipeResponse.Fail($"Unknown command '{request.Command}'."),
    };

    private PipeResponse RunNow(bool isAdministrator)
    {
        if (!_scheduler.RequestRun())
        {
            return PipeResponse.Fail("A speed test is already running.");
        }

        LogRunRequested();
        return Success(isAdministrator);
    }

    private PipeResponse SaveSettings(MonitorSettings? settings, bool isAdministrator)
    {
        if (!isAdministrator)
        {
            return PipeResponse.Fail(AdministratorsOnly);
        }

        if (settings is null)
        {
            return PipeResponse.Fail("No settings were sent.");
        }

        settings = settings.Normalize();
        if (settings.Validate() is { } error)
        {
            return PipeResponse.Fail(error);
        }

        try
        {
            _settings.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSaveFailed(ex);
            return PipeResponse.Fail($"Could not save the settings: {ex.Message}");
        }

        return Success(isAdministrator, settings);
    }

    private PipeResponse SetToken(string? token, bool isAdministrator)
    {
        if (!isAdministrator)
        {
            return PipeResponse.Fail(AdministratorsOnly);
        }

        try
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                _tokens.Delete();
                LogTokenCleared();
            }
            else
            {
                _tokens.Write(token.Trim());
                LogTokenStored();
            }
        }
#pragma warning disable CA1031 // Any Credential Manager failure is reported to the tray app instead of dropping the connection.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogTokenWriteFailed(ex);
            return PipeResponse.Fail($"Could not store the token in Credential Manager: {ex.Message}");
        }

        return Success(isAdministrator);
    }

    private PipeResponse Success(bool isAdministrator, MonitorSettings? settings = null)
    {
        var status = _state.Snapshot();
        status.HasToken = HasToken();
        status.HasHomeAssistantUrl = !string.IsNullOrWhiteSpace(_settings.Current.HomeAssistantUrl);
        status.CanEditSettings = isAdministrator;
        return new PipeResponse { Ok = true, Status = status, Settings = settings };
    }

    private bool HasToken()
    {
        try
        {
            return !string.IsNullOrEmpty(_tokens.Read());
        }
#pragma warning disable CA1031 // A Credential Manager failure shows as "no token"; it is logged.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogTokenReadFailed(ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Speed test requested from the tray app")]
    private partial void LogRunRequested();

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not save the settings")]
    private partial void LogSaveFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Home Assistant token stored in Credential Manager")]
    private partial void LogTokenStored();

    [LoggerMessage(Level = LogLevel.Information, Message = "Home Assistant token removed from Credential Manager")]
    private partial void LogTokenCleared();

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not store the Home Assistant token in Credential Manager")]
    private partial void LogTokenWriteFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not read the Home Assistant token from Credential Manager")]
    private partial void LogTokenReadFailed(Exception exception);
}
