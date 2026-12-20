using BandwidthMonitor.Core.SpeedTest;
using Microsoft.Extensions.Logging;

namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// Default <see cref="IMonitorState"/>.
/// </summary>
public sealed partial class MonitorState : IMonitorState
{
    private readonly IResultStore _store;
    private readonly TimeProvider _time;
    private readonly ILogger<MonitorState> _logger;
    private readonly Lock _lock = new();
    private readonly MonitorStatus _status;

    /// <summary>
    /// Initializes a new instance of the <see cref="MonitorState"/> class, with the last saved result.
    /// </summary>
    /// <param name="store">Keeps the last result across restarts.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">The logger.</param>
    public MonitorState(IResultStore store, TimeProvider time, ILogger<MonitorState> logger)
    {
        _store = store;
        _time = time;
        _logger = logger;
        _status = new MonitorStatus { ServiceStartedAt = time.GetLocalNow() };

        var saved = LoadSaved();
        if (saved is not null)
        {
            _status.LastTestTime = saved.LastTestTime;
            _status.DownloadMbps = saved.DownloadMbps;
            _status.UploadMbps = saved.UploadMbps;
        }
    }

    /// <inheritdoc />
    public bool TestRunning
    {
        get
        {
            lock (_lock)
            {
                return _status.TestRunning;
            }
        }

        set
        {
            lock (_lock)
            {
                _status.TestRunning = value;
            }
        }
    }

    /// <inheritdoc />
    public MonitorStatus Snapshot()
    {
        lock (_lock)
        {
            return new MonitorStatus
            {
                ServiceStartedAt = _status.ServiceStartedAt,
                TestRunning = _status.TestRunning,
                LastTestTime = _status.LastTestTime,
                DownloadMbps = _status.DownloadMbps,
                UploadMbps = _status.UploadMbps,
                NextTestTime = _status.NextTestTime,
                LastError = _status.LastError,
                LastErrorTime = _status.LastErrorTime,
                HomeAssistantError = _status.HomeAssistantError,
            };
        }
    }

    /// <inheritdoc />
    public void SetNextTest(DateTimeOffset? nextTest)
    {
        lock (_lock)
        {
            _status.NextTestTime = nextTest;
        }
    }

    /// <inheritdoc />
    public void RecordSuccess(SpeedTestResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        lock (_lock)
        {
            _status.LastTestTime = result.Time;
            _status.DownloadMbps = result.DownloadMbps;
            _status.UploadMbps = result.UploadMbps;
            _status.LastError = null;
            _status.LastErrorTime = null;
        }

        try
        {
            _store.Save(new SavedResult(result.Time, result.DownloadMbps, result.UploadMbps));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSaveFailed(ex);
        }
    }

    /// <inheritdoc />
    public void RecordFailure(string reason)
    {
        lock (_lock)
        {
            _status.LastError = reason;
            _status.LastErrorTime = _time.GetLocalNow();
        }
    }

    /// <inheritdoc />
    public void SetHomeAssistantError(string? reason)
    {
        lock (_lock)
        {
            _status.HomeAssistantError = reason;
        }
    }

    private SavedResult? LoadSaved()
    {
        try
        {
            return _store.Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogLoadFailed(ex);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read the last result")]
    private partial void LogLoadFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save the last result")]
    private partial void LogSaveFailed(Exception exception);
}
