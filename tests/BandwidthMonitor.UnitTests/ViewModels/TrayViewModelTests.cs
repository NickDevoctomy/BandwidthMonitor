using System.IO;
using System.IO.Abstractions.TestingHelpers;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Hosting;
using BandwidthMonitor.UnitTests.TestDoubles;
using BandwidthMonitor.ViewModels;
using Microsoft.Extensions.Time.Testing;

namespace BandwidthMonitor.UnitTests.ViewModels;

public sealed class TrayViewModelTests
{
    private static readonly DateTimeOffset LastTest = new(2026, 12, 20, 9, 30, 15, TimeSpan.Zero);

    private readonly IServiceManager _service = Substitute.For<IServiceManager>();
    private readonly IControlClient _client = Substitute.For<IControlClient>();
    private readonly ITokenSynchronizer _tokens = Substitute.For<ITokenSynchronizer>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly IShellLauncher _shell = Substitute.For<IShellLauncher>();
    private readonly MockFileSystem _fileSystem = new();
    private readonly AppPaths _paths = new(@"C:\data");
    private readonly IAppLifetime _lifetime = Substitute.For<IAppLifetime>();
    private readonly FakeTimeProvider _time = new();
    private readonly List<TrayErrorEventArgs> _errors = [];
    private MonitorStatus _status = new()
    {
        LastTestTime = LastTest,
        DownloadMbps = 512.25,
        UploadMbps = 21.5,
        NextTestTime = LastTest.AddMinutes(30),
        HasToken = true,
        HasHomeAssistantUrl = true,
    };

    public TrayViewModelTests()
    {
        _service.Query().Returns(ServiceState.Running);
        _client.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(_ => new PipeResponse { Ok = true, Status = _status });
    }

    public static TheoryData<bool, bool, string?, string> HomeAssistantCases => new()
    {
        { false, true, null, "Home Assistant: not set up" },
        { true, false, null, "Home Assistant: not set up" },
        { true, true, "Response status code does not indicate success: 401 (Unauthorized).", "Home Assistant: update failed (see log)" },
        { true, true, null, "Home Assistant: OK" },
    };

    [Fact]
    public void GivenANewMenu_WhenNothingIsKnownYet_ThenItShowsThePlaceholders()
    {
        // Act
        var tray = CreateTray();

        // Assert
        Assert.Equal("Last Test @ Never", tray.LastTestText);
        Assert.Equal("Download: N/A", tray.DownloadText);
        Assert.Equal("Upload: N/A", tray.UploadText);
        Assert.Equal("Service: checking...", tray.StatusText);
        Assert.Equal(string.Empty, tray.HomeAssistantText);
        Assert.Equal("Bandwidth Monitor", tray.ToolTipText);
        Assert.True(tray.IsWarning);
    }

    [Fact]
    public async Task GivenARunningService_WhenRefreshing_ThenTheLastResultIsShown()
    {
        // Arrange
        var tray = CreateTray();

        // Act
        await tray.RefreshAsync();

        // Assert
        Assert.Equal("Last Test @ 2026-12-20 09:30:15", tray.LastTestText);
        Assert.Equal($"Download: {512.25} Mbps", tray.DownloadText);
        Assert.Equal($"Upload: {21.5} Mbps", tray.UploadText);
        Assert.Equal("Next test @ 10:00", tray.StatusText);
        Assert.Equal("Home Assistant: OK", tray.HomeAssistantText);
        Assert.Equal("Bandwidth Monitor - Last: 2026-12-20 09:30:15", tray.ToolTipText);
        Assert.False(tray.IsWarning);
        Assert.Equal(ServiceState.Running, tray.ServiceState);
        await _tokens.Received(1).SyncAsync(_status, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenNoResultYet_WhenRefreshing_ThenThePlaceholdersStay()
    {
        // Arrange
        _status = new MonitorStatus();
        var tray = CreateTray();

        // Act
        await tray.RefreshAsync();

        // Assert
        Assert.Equal("Last Test @ Never", tray.LastTestText);
        Assert.Equal("Download: N/A", tray.DownloadText);
        Assert.Equal("Upload: N/A", tray.UploadText);
        Assert.Equal("Service: running", tray.StatusText);
        Assert.Equal("Bandwidth Monitor", tray.ToolTipText);
    }

    [Fact]
    public async Task GivenATestIsRunning_WhenRefreshing_ThenTheMenuAndTooltipSaySo()
    {
        // Arrange
        _status.TestRunning = true;
        var tray = CreateTray();

        // Act
        await tray.RefreshAsync();

        // Assert
        Assert.Equal("Running speed test...", tray.StatusText);
        Assert.Equal("Running speed test...", tray.ToolTipText);
        Assert.True(tray.TestRunning);
        Assert.False(tray.RunNowCommand.CanExecute(null));
    }

    [Fact]
    public async Task GivenTheLastTestFailed_WhenRefreshing_ThenTheMenuAndNotificationStayShortAndTheIconWarns()
    {
        // Arrange
        _status.LastError = "Could not run 'speedtest': a long message that belongs in the log";
        _status.LastErrorTime = LastTest;
        var tray = CreateTray();

        // Act
        await tray.RefreshAsync();
        await tray.RefreshAsync();

        // Assert
        Assert.Equal("Last test failed (see log)", tray.StatusText);
        Assert.True(tray.IsWarning);
        var error = Assert.Single(_errors);
        Assert.Equal("Speed Test Failed", error.Title);
        Assert.Equal("The speed test failed. Choose Open Log for details.", error.Message);
    }

    [Fact]
    public async Task GivenAFailureWithNoListener_WhenRefreshing_ThenNothingBreaks()
    {
        // Arrange
        _status.LastError = "no network";
        _status.LastErrorTime = LastTest;
        var tray = CreateTray(listen: false);

        // Act
        var exception = await Record.ExceptionAsync(tray.RefreshAsync);

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task GivenNoErrorListener_WhenCommandsFail_ThenNothingBreaks()
    {
        // Arrange
        _client.RunNowAsync(Arg.Any<CancellationToken>()).Returns(PipeResponse.Fail("busy"));
        _service.StopAsync().Returns(Task.FromException(new TimeoutException("did not stop")));
        var tray = CreateTray(listen: false);
        await tray.RefreshAsync();

        // Act
        var exception = await Record.ExceptionAsync(async () =>
        {
            await tray.RunNowCommand.ExecuteAsync(null);
            await tray.StopServiceCommand.ExecuteAsync(null);
            tray.OpenLogCommand.Execute(null);
        });

        // Assert
        Assert.Null(exception);
    }

    [Theory]
    [MemberData(nameof(HomeAssistantCases))]
    public async Task GivenHomeAssistantState_WhenRefreshing_ThenItIsDescribed(bool hasUrl, bool hasToken, string? error, string expected)
    {
        // Arrange
        _status.HasHomeAssistantUrl = hasUrl;
        _status.HasToken = hasToken;
        _status.HomeAssistantError = error;
        var tray = CreateTray();

        // Act
        await tray.RefreshAsync();

        // Assert
        Assert.Equal(expected, tray.HomeAssistantText);
    }

    [Theory]
    [InlineData(ServiceState.NotInstalled, "Service: not installed")]
    [InlineData(ServiceState.Stopped, "Service: stopped")]
    [InlineData(ServiceState.Starting, "Service: starting...")]
    [InlineData(ServiceState.Stopping, "Service: stopping...")]
    public async Task GivenTheServiceIsNotRunning_WhenRefreshing_ThenItsStateIsShownWithoutAskingIt(ServiceState state, string expected)
    {
        // Arrange
        _service.Query().Returns(state);
        var tray = CreateTray();

        // Act
        await tray.RefreshAsync();

        // Assert
        Assert.Equal(expected, tray.StatusText);
        Assert.Equal("Bandwidth Monitor - service not running", tray.ToolTipText);
        Assert.Equal(string.Empty, tray.HomeAssistantText);
        Assert.True(tray.IsWarning);
        await _client.DidNotReceiveWithAnyArgs().GetStatusAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenTheServiceDoesNotAnswer_WhenRefreshing_ThenItIsShownAsNotResponding()
    {
        // Arrange
        _client.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(PipeResponse.Fail("pipe gone"));
        var tray = CreateTray();

        // Act
        await tray.RefreshAsync();

        // Assert
        Assert.Equal("Service: not responding", tray.StatusText);
        Assert.True(tray.IsWarning);
        await _tokens.DidNotReceiveWithAnyArgs().SyncAsync(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenARefreshInProgress_WhenRefreshingAgain_ThenTheSecondReturnsAtOnce()
    {
        // Arrange
        var reply = new TaskCompletionSource<PipeResponse>();
        _client.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(reply.Task);
        var tray = CreateTray();
        var first = tray.RefreshAsync();

        // Act
        await tray.RefreshAsync();
        reply.SetResult(new PipeResponse { Ok = true, Status = _status });
        await first;

        // Assert
        _service.Received(1).Query();
    }

    [Fact]
    public async Task GivenAStartedMenu_WhenThePollIntervalPasses_ThenItRefreshes()
    {
        // Arrange
        var tray = CreateTray();

        // Act
        tray.Start();
        tray.Start();
        _time.Advance(TrayViewModel.PollInterval);
        await Eventually.WaitUntilAsync(() => tray.ServiceState == ServiceState.Running, "the menu has refreshed");

        // Assert
        _service.Received().Query();
        tray.Dispose();
    }

    [Fact]
    public void GivenAMenuThatNeverStarted_WhenDisposed_ThenNothingHappens()
    {
        // Arrange
        var tray = CreateTray();

        // Act
        var exception = Record.Exception(tray.Dispose);

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task GivenARunningService_WhenRunTestNowIsChosen_ThenATestIsRequested()
    {
        // Arrange
        _client.RunNowAsync(Arg.Any<CancellationToken>()).Returns(new PipeResponse { Ok = true });
        var tray = CreateTray();
        await tray.RefreshAsync();

        // Act
        await tray.RunNowCommand.ExecuteAsync(null);

        // Assert
        await _client.Received(1).RunNowAsync(Arg.Any<CancellationToken>());
        Assert.Empty(_errors);
    }

    [Theory]
    [InlineData("A speed test is already running.", "A speed test is already running.")]
    [InlineData(null, "The service did not start a test.")]
    public async Task GivenTheServiceRefusesATest_WhenRunTestNowIsChosen_ThenTheReasonIsShown(string? reason, string expected)
    {
        // Arrange
        _client.RunNowAsync(Arg.Any<CancellationToken>()).Returns(new PipeResponse { Ok = false, Error = reason });
        var tray = CreateTray();
        await tray.RefreshAsync();

        // Act
        await tray.RunNowCommand.ExecuteAsync(null);

        // Assert
        var error = Assert.Single(_errors);
        Assert.Equal("Run Test Now", error.Title);
        Assert.Equal(expected, error.Message);
    }

    [Fact]
    public async Task GivenAStoppedService_WhenStartIsChosen_ThenItIsStarted()
    {
        // Arrange
        _service.Query().Returns(ServiceState.Stopped);
        var tray = CreateTray();
        await tray.RefreshAsync();

        // Act
        Assert.True(tray.StartServiceCommand.CanExecute(null));
        Assert.False(tray.StopServiceCommand.CanExecute(null));
        Assert.False(tray.RunNowCommand.CanExecute(null));
        await tray.StartServiceCommand.ExecuteAsync(null);

        // Assert
        await _service.Received(1).StartAsync();
        _service.Received(2).Query();
    }

    [Fact]
    public async Task GivenARunningService_WhenStopIsChosen_ThenItIsStopped()
    {
        // Arrange
        var tray = CreateTray();
        await tray.RefreshAsync();

        // Act
        Assert.True(tray.StopServiceCommand.CanExecute(null));
        Assert.False(tray.StartServiceCommand.CanExecute(null));
        await tray.StopServiceCommand.ExecuteAsync(null);

        // Assert
        await _service.Received(1).StopAsync();
    }

    [Fact]
    public async Task GivenAccessIsDenied_WhenStartIsChosen_ThenTheInnerReasonIsShown()
    {
        // Arrange
        _service.Query().Returns(ServiceState.Stopped);
        _service.StartAsync().Returns(Task.FromException(new InvalidOperationException("Cannot start", new UnauthorizedAccessException("Access is denied"))));
        var tray = CreateTray();
        await tray.RefreshAsync();

        // Act
        await tray.StartServiceCommand.ExecuteAsync(null);

        // Assert
        var error = Assert.Single(_errors);
        Assert.Equal("Start Service", error.Title);
        Assert.Equal("Access is denied", error.Message);
    }

    [Fact]
    public async Task GivenTheServiceTakesTooLong_WhenStopIsChosen_ThenTheTimeoutIsShown()
    {
        // Arrange
        _service.StopAsync().Returns(Task.FromException(new TimeoutException("did not stop")));
        var tray = CreateTray();
        await tray.RefreshAsync();

        // Act
        await tray.StopServiceCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("did not stop", Assert.Single(_errors).Message);
    }

    [Fact]
    public void GivenTheMenu_WhenSettingsIsChosen_ThenTheSettingsDialogOpens()
    {
        // Arrange
        var tray = CreateTray();

        // Act
        tray.OpenSettingsCommand.Execute(null);

        // Assert
        _dialogs.Received(1).ShowSettings();
    }

    [Fact]
    public void GivenSeveralLogs_WhenOpenLogIsChosen_ThenTheNewestOpens()
    {
        // Arrange
        _fileSystem.AddFile(Path.Combine(_paths.LogDirectory, "service-20261219.log"), new MockFileData(string.Empty));
        _fileSystem.AddFile(Path.Combine(_paths.LogDirectory, "service-20261220.log"), new MockFileData(string.Empty));
        var tray = CreateTray();

        // Act
        tray.OpenLogCommand.Execute(null);

        // Assert
        _shell.Received(1).Open(Path.Combine(_paths.LogDirectory, "service-20261220.log"));
    }

    [Fact]
    public void GivenAnEmptyLogFolder_WhenOpenLogIsChosen_ThenTheFolderOpens()
    {
        // Arrange
        _fileSystem.AddDirectory(_paths.LogDirectory);
        var tray = CreateTray();

        // Act
        tray.OpenLogCommand.Execute(null);

        // Assert
        _shell.Received(1).Open(_paths.LogDirectory);
    }

    [Fact]
    public void GivenNoLogFolder_WhenOpenLogIsChosen_ThenTheUserIsTold()
    {
        // Arrange
        var tray = CreateTray();

        // Act
        tray.OpenLogCommand.Execute(null);

        // Assert
        Assert.Equal("Open Log", Assert.Single(_errors).Title);
        _shell.DidNotReceiveWithAnyArgs().Open(default!);
    }

    [Fact]
    public void GivenTheMenu_WhenExitIsChosen_ThenTheTrayAppShutsDown()
    {
        // Arrange
        var tray = CreateTray();

        // Act
        tray.ExitCommand.Execute(null);

        // Assert
        _lifetime.Received(1).Shutdown();
    }

    private TrayViewModel CreateTray(bool listen = true)
    {
        var tray = new TrayViewModel(_service, _client, _tokens, _dialogs, _shell, _fileSystem, _paths, _lifetime, new InlineDispatcher(), _time);
        if (listen)
        {
            tray.ErrorRaised += (_, e) => _errors.Add(e);
        }

        return tray;
    }
}
