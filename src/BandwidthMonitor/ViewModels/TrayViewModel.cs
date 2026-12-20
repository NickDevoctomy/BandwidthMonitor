using System.Globalization;
using System.IO.Abstractions;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Hosting;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Core.Threading;
using BandwidthMonitor.Hosting;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BandwidthMonitor.ViewModels;

/// <summary>
/// The tray icon and its menu: the latest result, the service's state, and the commands to control it.
/// Polls the service every <see cref="PollInterval"/>.
/// </summary>
public sealed partial class TrayViewModel : ObservableObject, IStartable, IDisposable
{
    /// <summary>How often the service is asked for its status.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(3);

    private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";

    private readonly IServiceManager _service;
    private readonly IControlClient _client;
    private readonly ITokenSynchronizer _tokens;
    private readonly IDialogService _dialogs;
    private readonly IShellLauncher _shell;
    private readonly IFileSystem _fileSystem;
    private readonly IAppPaths _paths;
    private readonly IAppLifetime _lifetime;
    private readonly IUiDispatcher _dispatcher;
    private readonly TimeProvider _time;
    private ITimer? _timer;
    private bool _refreshing;
    private DateTimeOffset? _lastShownError;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrayViewModel"/> class.
    /// </summary>
    /// <param name="service">Queries, starts and stops the service.</param>
    /// <param name="client">Talks to the service.</param>
    /// <param name="tokens">Gives the service the user's token.</param>
    /// <param name="dialogs">Opens the Settings dialog.</param>
    /// <param name="shell">Opens the log.</param>
    /// <param name="fileSystem">Finds the newest log file.</param>
    /// <param name="paths">Where the service's logs are.</param>
    /// <param name="lifetime">Exits the tray app.</param>
    /// <param name="dispatcher">The UI thread.</param>
    /// <param name="time">The clock and timers.</param>
    public TrayViewModel(
        IServiceManager service,
        IControlClient client,
        ITokenSynchronizer tokens,
        IDialogService dialogs,
        IShellLauncher shell,
        IFileSystem fileSystem,
        IAppPaths paths,
        IAppLifetime lifetime,
        IUiDispatcher dispatcher,
        TimeProvider time)
    {
        _service = service;
        _client = client;
        _tokens = tokens;
        _dialogs = dialogs;
        _shell = shell;
        _fileSystem = fileSystem;
        _paths = paths;
        _lifetime = lifetime;
        _dispatcher = dispatcher;
        _time = time;
    }

    /// <summary>Raised when an error should be shown as a notification.</summary>
    public event EventHandler<TrayErrorEventArgs>? ErrorRaised;

    /// <summary>Gets the time of the last successful test.</summary>
    [ObservableProperty]
    public partial string LastTestText { get; private set; } = "Last Test @ Never";

    /// <summary>Gets the last download speed.</summary>
    [ObservableProperty]
    public partial string DownloadText { get; private set; } = "Download: N/A";

    /// <summary>Gets the last upload speed.</summary>
    [ObservableProperty]
    public partial string UploadText { get; private set; } = "Upload: N/A";

    /// <summary>Gets what the service is doing.</summary>
    [ObservableProperty]
    public partial string StatusText { get; private set; } = "Service: checking...";

    /// <summary>Gets whether results reach Home Assistant.</summary>
    [ObservableProperty]
    public partial string HomeAssistantText { get; private set; } = string.Empty;

    /// <summary>Gets the tray icon's tooltip.</summary>
    [ObservableProperty]
    public partial string ToolTipText { get; private set; } = "Bandwidth Monitor";

    /// <summary>Gets a value indicating whether the icon should show a warning: the service is not running, or the last test failed.</summary>
    [ObservableProperty]
    public partial bool IsWarning { get; private set; } = true;

    /// <summary>Gets the service's state.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartServiceCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopServiceCommand))]
    [NotifyCanExecuteChangedFor(nameof(RunNowCommand))]
    public partial ServiceState ServiceState { get; private set; } = ServiceState.Stopped;

    /// <summary>Gets a value indicating whether a test is running.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunNowCommand))]
    public partial bool TestRunning { get; private set; }

    /// <inheritdoc />
    public void Start()
    {
        _timer ??= _time.CreateTimer(_ => _dispatcher.Post(() => _ = RefreshAsync()), null, TimeSpan.Zero, PollInterval);
    }

    /// <inheritdoc />
    public void Dispose() => _timer?.Dispose();

    /// <summary>Reads the service's state and status and updates the menu.</summary>
    /// <returns>A task that completes when the menu is up to date. It does not fault.</returns>
    public async Task RefreshAsync()
    {
        if (_refreshing)
        {
            return;
        }

        _refreshing = true;
        try
        {
            var state = _service.Query();
            MonitorStatus? status = null;
            if (state == ServiceState.Running)
            {
                var response = await _client.GetStatusAsync(CancellationToken.None).ConfigureAwait(true);
                status = response.Ok ? response.Status : null;
                if (status is not null)
                {
                    await _tokens.SyncAsync(status, CancellationToken.None).ConfigureAwait(true);
                }
            }

            Apply(state, status);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private static string Format(DateTimeOffset time) => time.ToString(TimeFormat, CultureInfo.CurrentCulture);

    private static string FormatSpeed(double? mbps) =>
        mbps is { } value ? string.Create(CultureInfo.CurrentCulture, $"{value} Mbps") : "N/A";

    private static string DescribeHomeAssistant(MonitorStatus status)
    {
        if (!status.HasHomeAssistantUrl || !status.HasToken)
        {
            return "Home Assistant: not set up";
        }

        // The error itself is in the service log; the menu only says that it happened.
        return status.HomeAssistantError is null ? "Home Assistant: OK" : "Home Assistant: update failed (see log)";
    }

    private static string DescribeState(ServiceState state, MonitorStatus? status) => state switch
    {
        ServiceState.NotInstalled => "Service: not installed",
        ServiceState.Stopped => "Service: stopped",
        ServiceState.Starting => "Service: starting...",
        ServiceState.Stopping => "Service: stopping...",
        _ when status is null => "Service: not responding",
        _ when status.TestRunning => "Running speed test...",
        _ when status.LastError is not null => "Last test failed (see log)",
        _ when status.NextTestTime is { } next => $"Next test @ {next.ToString("HH:mm", CultureInfo.CurrentCulture)}",
        _ => "Service: running",
    };

    private static string DescribeToolTip(ServiceState state, MonitorStatus? status)
    {
        if (status?.TestRunning == true)
        {
            return "Running speed test...";
        }

        if (state != ServiceState.Running)
        {
            return "Bandwidth Monitor - service not running";
        }

        return status?.LastTestTime is { } last ? $"Bandwidth Monitor - Last: {Format(last)}" : "Bandwidth Monitor";
    }

    private void Apply(ServiceState state, MonitorStatus? status)
    {
        ServiceState = state;
        TestRunning = status?.TestRunning == true;

        if (status is not null)
        {
            LastTestText = $"Last Test @ {(status.LastTestTime is { } last ? Format(last) : "Never")}";
            DownloadText = $"Download: {FormatSpeed(status.DownloadMbps)}";
            UploadText = $"Upload: {FormatSpeed(status.UploadMbps)}";
            HomeAssistantText = DescribeHomeAssistant(status);
            ShowNewError(status);
        }
        else
        {
            HomeAssistantText = string.Empty;
        }

        StatusText = DescribeState(state, status);
        ToolTipText = DescribeToolTip(state, status);
        IsWarning = status is null || status.LastError is not null;
    }

    private void ShowNewError(MonitorStatus status)
    {
        if (status.LastErrorTime is not { } errorTime || errorTime == _lastShownError)
        {
            return;
        }

        _lastShownError = errorTime;
        ErrorRaised?.Invoke(this, new TrayErrorEventArgs("Speed Test Failed", "The speed test failed. Choose Open Log for details."));
    }

    private bool CanRunNow() => ServiceState == ServiceState.Running && !TestRunning;

    [RelayCommand(CanExecute = nameof(CanRunNow))]
    private async Task RunNowAsync()
    {
        var response = await _client.RunNowAsync(CancellationToken.None).ConfigureAwait(true);
        if (!response.Ok)
        {
            ErrorRaised?.Invoke(this, new TrayErrorEventArgs("Run Test Now", response.Error ?? "The service did not start a test."));
        }

        await RefreshAsync().ConfigureAwait(true);
    }

    private bool CanStartService() => ServiceState == ServiceState.Stopped;

    [RelayCommand(CanExecute = nameof(CanStartService))]
    private Task StartServiceAsync() => ChangeServiceAsync(_service.StartAsync, "Start Service");

    private bool CanStopService() => ServiceState == ServiceState.Running;

    [RelayCommand(CanExecute = nameof(CanStopService))]
    private Task StopServiceAsync() => ChangeServiceAsync(_service.StopAsync, "Stop Service");

    private async Task ChangeServiceAsync(Func<Task> change, string title)
    {
        try
        {
            await change().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException)
        {
            ErrorRaised?.Invoke(this, new TrayErrorEventArgs(title, ex.InnerException?.Message ?? ex.Message));
        }

        await RefreshAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void OpenSettings() => _dialogs.ShowSettings();

    [RelayCommand]
    private void OpenLog()
    {
        if (!_fileSystem.Directory.Exists(_paths.LogDirectory))
        {
            ErrorRaised?.Invoke(this, new TrayErrorEventArgs("Open Log", $"There is no log yet in {_paths.LogDirectory}."));
            return;
        }

        var newest = _fileSystem.Directory.GetFiles(_paths.LogDirectory, "service-*.log")
            .OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        _shell.Open(newest ?? _paths.LogDirectory);
    }

    [RelayCommand]
    private void Exit() => _lifetime.Shutdown();
}
