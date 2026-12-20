using Microsoft.Extensions.Logging;

namespace BandwidthMonitor.Core.Settings;

/// <summary>
/// Default <see cref="ISettingsProvider"/>.
/// </summary>
public sealed partial class SettingsProvider : ISettingsProvider
{
    private readonly ISettingsStore _store;
    private readonly ILogger<SettingsProvider> _logger;
    private readonly Lock _lock = new();
    private MonitorSettings _current;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsProvider"/> class.
    /// </summary>
    /// <param name="store">Reads and writes the settings file.</param>
    /// <param name="logger">The logger.</param>
    public SettingsProvider(ISettingsStore store, ILogger<SettingsProvider> logger)
    {
        _store = store;
        _logger = logger;
        try
        {
            _current = store.Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            LogLoadFailed(ex);
            _current = new MonitorSettings();
        }
    }

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public MonitorSettings Current
    {
        get
        {
            lock (_lock)
            {
                return _current;
            }
        }
    }

    /// <inheritdoc />
    public void Save(MonitorSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_lock)
        {
            _store.Save(settings);
            _current = settings;
        }

        LogSaved(settings.IntervalMinutes, settings.SpeedtestPath, settings.HomeAssistantUrl);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not read the settings; using the defaults")]
    private partial void LogLoadFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Settings saved: every {Interval} min, speedtest '{Path}', Home Assistant '{Url}'")]
    private partial void LogSaved(int interval, string path, string url);
}
