using System.Globalization;
using System.IO;
using System.Net.Http;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Hosting;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BandwidthMonitor.ViewModels;

/// <summary>
/// The Settings dialog. Settings are changed through the running service; the token is kept in the user's
/// Credential Manager, so it can be set before the service is started, and is passed to the service when it runs.
/// The Home Assistant test runs from here, with the values in the dialog, so they can be checked before saving.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IServiceManager _service;
    private readonly IControlClient _client;
    private readonly ISettingsStore _store;
    private readonly ITokenStore _userTokens;
    private readonly IDialogService _dialogs;
    private readonly IHomeAssistantClient _homeAssistant;
    private readonly ILogger<SettingsViewModel> _logger;
    private MonitorSettings _loaded = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsViewModel"/> class.
    /// </summary>
    /// <param name="service">Tells whether the service is running.</param>
    /// <param name="client">Reads and saves the settings through the service.</param>
    /// <param name="store">Reads the settings file while the service is stopped.</param>
    /// <param name="userTokens">The signed-in user's copy of the token.</param>
    /// <param name="dialogs">Picks the speedtest program.</param>
    /// <param name="homeAssistant">Runs the Home Assistant test.</param>
    /// <param name="logger">Logs the Home Assistant test's result.</param>
    public SettingsViewModel(
        IServiceManager service,
        IControlClient client,
        ISettingsStore store,
        ITokenStore userTokens,
        IDialogService dialogs,
        IHomeAssistantClient homeAssistant,
        ILogger<SettingsViewModel> logger)
    {
        _service = service;
        _client = client;
        _store = store;
        _userTokens = userTokens;
        _dialogs = dialogs;
        _homeAssistant = homeAssistant;
        _logger = logger;
        Apply(_loaded);
    }

    /// <summary>Raised when the dialog should close, after saving or cancelling.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Gets or sets the time between tests, in minutes.</summary>
    [ObservableProperty]
    public partial int IntervalMinutes { get; set; }

    /// <summary>Gets or sets a value indicating whether a test runs when the service starts.</summary>
    [ObservableProperty]
    public partial bool RunOnStart { get; set; }

    /// <summary>Gets or sets the speedtest program.</summary>
    [ObservableProperty]
    public partial string SpeedtestPath { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether Ookla's licence and GDPR terms are accepted on the service's behalf.</summary>
    [ObservableProperty]
    public partial bool AcceptSpeedtestLicense { get; set; }

    /// <summary>Gets or sets how long a test may take, in seconds.</summary>
    [ObservableProperty]
    public partial int SpeedtestTimeoutSeconds { get; set; }

    /// <summary>Gets or sets the Home Assistant URL.</summary>
    [ObservableProperty]
    public partial string HomeAssistantUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the download entity.</summary>
    [ObservableProperty]
    public partial string DownloadEntityId { get; set; } = string.Empty;

    /// <summary>Gets or sets the upload entity.</summary>
    [ObservableProperty]
    public partial string UploadEntityId { get; set; } = string.Empty;

    /// <summary>Gets or sets a new token typed by the user; empty keeps the saved one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TokenStatusText))]
    public partial string NewToken { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether the user's Credential Manager holds a token.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TokenStatusText))]
    [NotifyCanExecuteChangedFor(nameof(ClearTokenCommand))]
    public partial bool HasSavedToken { get; private set; }

    /// <summary>Gets a value indicating whether the service is running and answered.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearTokenCommand))]
    public partial bool IsServiceReachable { get; private set; }

    /// <summary>Gets a value indicating whether the settings above the token can be changed.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearTokenCommand))]
    public partial bool CanEditSettings { get; private set; }

    /// <summary>Gets why some settings can't be changed, or <see langword="null"/>.</summary>
    [ObservableProperty]
    public partial string? InfoMessage { get; private set; }

    /// <summary>Gets the reason the last load or save failed, or <see langword="null"/>.</summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <summary>Gets the Home Assistant test's progress or result, or <see langword="null"/> before the first test.</summary>
    [ObservableProperty]
    public partial string? TestResult { get; private set; }

    /// <summary>Gets a value indicating whether the last Home Assistant test passed.</summary>
    [ObservableProperty]
    public partial bool TestPassed { get; private set; }

    /// <summary>Gets a description of the token's state, shown beside the token box.</summary>
    public string TokenStatusText => NewToken.Length > 0
        ? "The new token is saved when you click OK."
        : HasSavedToken ? "A token is saved in Credential Manager. Type a new one to replace it." : "No token saved.";

    /// <summary>Loads the settings: from the service when it is running, otherwise read-only from the settings file.</summary>
    /// <returns>A task that completes when the settings are shown.</returns>
    public async Task LoadAsync()
    {
        HasSavedToken = ReadUserToken() is not null;

        if (_service.Query() == ServiceState.Running)
        {
            var response = await _client.GetSettingsAsync(CancellationToken.None).ConfigureAwait(true);
            if (response is { Ok: true, Settings: { } settings, Status: { } status })
            {
                IsServiceReachable = true;
                CanEditSettings = status.CanEditSettings;
                InfoMessage = status.CanEditSettings ? null : "Only an administrator can change these settings.";
                Apply(settings);
                return;
            }
        }

        IsServiceReachable = false;
        CanEditSettings = false;
        InfoMessage = "The service is not running, so these settings are read-only. Start the service to change them. You can still save a token.";
        try
        {
            Apply(_store.Load());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"Couldn't read the settings: {ex.Message}";
        }
    }

    private static bool IsReadable(string? token) => !string.IsNullOrWhiteSpace(token);

    private void Apply(MonitorSettings settings)
    {
        _loaded = settings;
        IntervalMinutes = settings.IntervalMinutes;
        RunOnStart = settings.RunOnStart;
        SpeedtestPath = settings.SpeedtestPath;
        AcceptSpeedtestLicense = settings.AcceptSpeedtestLicense;
        SpeedtestTimeoutSeconds = settings.SpeedtestTimeoutSeconds;
        HomeAssistantUrl = settings.HomeAssistantUrl;
        DownloadEntityId = settings.DownloadEntityId;
        UploadEntityId = settings.UploadEntityId;
    }

    private MonitorSettings Build() => (_loaded with
    {
        IntervalMinutes = IntervalMinutes,
        RunOnStart = RunOnStart,
        SpeedtestPath = SpeedtestPath,
        AcceptSpeedtestLicense = AcceptSpeedtestLicense,
        SpeedtestTimeoutSeconds = SpeedtestTimeoutSeconds,
        HomeAssistantUrl = HomeAssistantUrl,
        DownloadEntityId = DownloadEntityId,
        UploadEntityId = UploadEntityId,
    }).Normalize();

    private string? ReadUserToken()
    {
        try
        {
            var token = _userTokens.Read();
            return IsReadable(token) ? token : null;
        }
#pragma warning disable CA1031 // Any Credential Manager failure is shown in the dialog.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            ErrorMessage = $"Couldn't read the token from Credential Manager: {ex.Message}";
            return null;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var settings = Build();
        if (CanEditSettings && settings.Validate() is { } invalid)
        {
            ErrorMessage = invalid;
            return;
        }

        var token = NewToken.Trim();
        if (token.Length > 0)
        {
            try
            {
                _userTokens.Write(token);
            }
#pragma warning disable CA1031 // Any Credential Manager failure is shown in the dialog.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                ErrorMessage = $"Couldn't save the token in Credential Manager: {ex.Message}";
                return;
            }

            HasSavedToken = true;
            NewToken = string.Empty;
        }

        if (CanEditSettings)
        {
            if (token.Length > 0 && !await SendAsync(_client.SetTokenAsync(token, CancellationToken.None)).ConfigureAwait(true))
            {
                return;
            }

            if (!await SendAsync(_client.SaveSettingsAsync(settings, CancellationToken.None)).ConfigureAwait(true))
            {
                return;
            }
        }

        ErrorMessage = null;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task<bool> SendAsync(Task<PipeResponse> request)
    {
        var response = await request.ConfigureAwait(true);
        if (response.Ok)
        {
            return true;
        }

        ErrorMessage = response.Error;
        return false;
    }

    private bool CanClearToken() => HasSavedToken && IsServiceReachable && CanEditSettings;

    /// <summary>Removes the token from the user's and the service's Credential Manager.</summary>
    [RelayCommand(CanExecute = nameof(CanClearToken))]
    private async Task ClearTokenAsync()
    {
        if (!await SendAsync(_client.SetTokenAsync(string.Empty, CancellationToken.None)).ConfigureAwait(true))
        {
            return;
        }

        try
        {
            _userTokens.Delete();
        }
#pragma warning disable CA1031 // Any Credential Manager failure is shown in the dialog.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            ErrorMessage = $"Couldn't remove the token from Credential Manager: {ex.Message}";
            return;
        }

        HasSavedToken = false;
        ErrorMessage = null;
    }

    /// <summary>
    /// Checks the Home Assistant URL, token and both entities: reads each entity's value and sets it to that same
    /// value. Uses the values in the dialog, and the typed token or else the saved one.
    /// </summary>
    [RelayCommand]
    private async Task TestHomeAssistantAsync()
    {
        TestPassed = false;
        var settings = Build();
        if (settings.HomeAssistantUrl.Length == 0)
        {
            TestResult = "Enter the Home Assistant URL to test.";
            return;
        }

        if (settings.Validate() is { } invalid)
        {
            TestResult = invalid;
            return;
        }

        var token = NewToken.Trim();
        if (token.Length == 0 && ReadUserToken() is { } saved)
        {
            token = saved;
        }

        if (token.Length == 0)
        {
            TestResult = "Enter an access token to test.";
            return;
        }

        TestResult = "Testing...";
        try
        {
            var download = await _homeAssistant.TestEntityAsync(settings.HomeAssistantUrl, token, settings.DownloadEntityId, CancellationToken.None).ConfigureAwait(true);
            var upload = await _homeAssistant.TestEntityAsync(settings.HomeAssistantUrl, token, settings.UploadEntityId, CancellationToken.None).ConfigureAwait(true);
            TestPassed = true;
            TestResult = string.Create(
                CultureInfo.CurrentCulture,
                $"Passed: {settings.DownloadEntityId} is {download} and {settings.UploadEntityId} is {upload}. Both were set to the value they already had.");
            LogTestPassed(settings.HomeAssistantUrl);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or TaskCanceledException)
        {
            TestResult = $"Failed: {ex.Message}";
            LogTestFailed(ex, settings.HomeAssistantUrl);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Home Assistant test passed for {Url}")]
    private partial void LogTestPassed(string url);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Home Assistant test failed for {Url}")]
    private partial void LogTestFailed(Exception exception, string url);

    [RelayCommand]
    private void Browse()
    {
        if (_dialogs.PickProgram(SpeedtestPath) is { } path)
        {
            SpeedtestPath = path;
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, EventArgs.Empty);
}
