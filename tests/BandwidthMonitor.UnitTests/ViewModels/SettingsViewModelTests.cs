using System.IO;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Hosting;
using BandwidthMonitor.UnitTests.TestDoubles;
using BandwidthMonitor.ViewModels;

namespace BandwidthMonitor.UnitTests.ViewModels;

public sealed class SettingsViewModelTests
{
    private readonly IServiceManager _service = Substitute.For<IServiceManager>();
    private readonly IControlClient _client = Substitute.For<IControlClient>();
    private readonly ISettingsStore _store = Substitute.For<ISettingsStore>();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly MonitorSettings _serviceSettings = new()
    {
        IntervalMinutes = 15,
        RunOnStart = false,
        SpeedtestPath = @"C:\Tools\speedtest.exe",
        AcceptSpeedtestLicense = false,
        SpeedtestTimeoutSeconds = 240,
        HomeAssistantUrl = "http://ha.local:8123",
        DownloadEntityId = "input_number.down",
        UploadEntityId = "input_number.up",
    };

    private int _closed;

    public SettingsViewModelTests()
    {
        _service.Query().Returns(ServiceState.Running);
        _client.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(Reply(canEdit: true));
        _client.SaveSettingsAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(new PipeResponse { Ok = true });
        _client.SetTokenAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(new PipeResponse { Ok = true });
        _store.Load().Returns(new MonitorSettings { IntervalMinutes = 45 });
    }

    public static TheoryData<PipeResponse> UnusableReplies => new()
    {
        PipeResponse.Fail("pipe gone"),
        new PipeResponse { Ok = true, Status = new MonitorStatus() },
        new PipeResponse { Ok = true, Settings = new MonitorSettings() },
    };

    [Fact]
    public void GivenANewDialog_WhenNothingIsLoaded_ThenTheDefaultsAreShown()
    {
        // Act
        var settings = CreateViewModel();

        // Assert
        Assert.Equal(30, settings.IntervalMinutes);
        Assert.Equal("speedtest", settings.SpeedtestPath);
        Assert.Equal("No token saved.", settings.TokenStatusText);
    }

    [Fact]
    public async Task GivenARunningServiceAndAnAdministrator_WhenLoading_ThenTheServicesSettingsAreEditable()
    {
        // Arrange
        _tokens.Token = "secret";
        var settings = CreateViewModel();

        // Act
        await settings.LoadAsync();

        // Assert
        Assert.Equal(15, settings.IntervalMinutes);
        Assert.False(settings.RunOnStart);
        Assert.Equal(@"C:\Tools\speedtest.exe", settings.SpeedtestPath);
        Assert.False(settings.AcceptSpeedtestLicense);
        Assert.Equal(240, settings.SpeedtestTimeoutSeconds);
        Assert.Equal("http://ha.local:8123", settings.HomeAssistantUrl);
        Assert.Equal("input_number.down", settings.DownloadEntityId);
        Assert.Equal("input_number.up", settings.UploadEntityId);
        Assert.True(settings.CanEditSettings);
        Assert.True(settings.IsServiceReachable);
        Assert.True(settings.HasSavedToken);
        Assert.Null(settings.InfoMessage);
        Assert.Equal("A token is saved in Credential Manager. Type a new one to replace it.", settings.TokenStatusText);
    }

    [Fact]
    public async Task GivenARunningServiceAndANonAdministrator_WhenLoading_ThenTheSettingsAreReadOnly()
    {
        // Arrange
        _client.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(Reply(canEdit: false));
        var settings = CreateViewModel();

        // Act
        await settings.LoadAsync();

        // Assert
        Assert.False(settings.CanEditSettings);
        Assert.Equal("Only an administrator can change these settings.", settings.InfoMessage);
        Assert.Equal(15, settings.IntervalMinutes);
    }

    [Fact]
    public async Task GivenAStoppedService_WhenLoading_ThenTheFileIsShownReadOnly()
    {
        // Arrange
        _service.Query().Returns(ServiceState.Stopped);
        var settings = CreateViewModel();

        // Act
        await settings.LoadAsync();

        // Assert
        Assert.Equal(45, settings.IntervalMinutes);
        Assert.False(settings.CanEditSettings);
        Assert.False(settings.IsServiceReachable);
        Assert.StartsWith("The service is not running", settings.InfoMessage, StringComparison.Ordinal);
        await _client.DidNotReceiveWithAnyArgs().GetSettingsAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(UnusableReplies))]
    public async Task GivenTheServiceGivesNoUsableReply_WhenLoading_ThenTheFileIsShownReadOnly(PipeResponse reply)
    {
        // Arrange
        _client.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(reply);
        var settings = CreateViewModel();

        // Act
        await settings.LoadAsync();

        // Assert
        Assert.Equal(45, settings.IntervalMinutes);
        Assert.False(settings.IsServiceReachable);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(InvalidDataException))]
    public async Task GivenTheFileCannotBeRead_WhenLoadingWhileStopped_ThenTheErrorIsShown(Type exceptionType)
    {
        // Arrange
        _service.Query().Returns(ServiceState.Stopped);
        _store.Load().Returns(_ => throw (Exception)Activator.CreateInstance(exceptionType, "locked")!);
        var settings = CreateViewModel();

        // Act
        await settings.LoadAsync();

        // Assert
        Assert.Equal("Couldn't read the settings: locked", settings.ErrorMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task GivenNoUsableSavedToken_WhenLoading_ThenNoTokenIsShown(string? token)
    {
        // Arrange
        _tokens.Token = token;
        var settings = CreateViewModel();

        // Act
        await settings.LoadAsync();

        // Assert
        Assert.False(settings.HasSavedToken);
    }

    [Fact]
    public async Task GivenCredentialManagerFails_WhenLoading_ThenTheErrorIsShown()
    {
        // Arrange
        var tokens = Substitute.For<ITokenStore>();
        tokens.Read().Returns(_ => throw new InvalidOperationException("vault locked"));
        var settings = CreateViewModel(tokens);

        // Act
        await settings.LoadAsync();

        // Assert
        Assert.Equal("Couldn't read the token from Credential Manager: vault locked", settings.ErrorMessage);
        Assert.False(settings.HasSavedToken);
    }

    [Fact]
    public async Task GivenEditedSettings_WhenSaving_ThenTheyAreSentToTheServiceAndTheDialogCloses()
    {
        // Arrange
        var settings = await LoadedAsync();
        settings.IntervalMinutes = 60;
        settings.HomeAssistantUrl = "http://ha.local:8123/ ";

        // Act
        await settings.SaveCommand.ExecuteAsync(null);

        // Assert
        await _client.Received(1).SaveSettingsAsync(_serviceSettings with { IntervalMinutes = 60 }, Arg.Any<CancellationToken>());
        await _client.DidNotReceiveWithAnyArgs().SetTokenAsync(default!, Arg.Any<CancellationToken>());
        Assert.Equal(1, _closed);
        Assert.Null(settings.ErrorMessage);
    }

    [Fact]
    public async Task GivenInvalidSettings_WhenSaving_ThenTheProblemIsShownAndNothingIsSent()
    {
        // Arrange
        var settings = await LoadedAsync();
        settings.IntervalMinutes = 0;

        // Act
        await settings.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("The test interval must be between 1 and 1440 minutes.", settings.ErrorMessage);
        await _client.DidNotReceiveWithAnyArgs().SaveSettingsAsync(default!, Arg.Any<CancellationToken>());
        Assert.Equal(0, _closed);
    }

    [Fact]
    public async Task GivenANewToken_WhenSaving_ThenItIsStoredForTheUserAndSentToTheService()
    {
        // Arrange
        var settings = await LoadedAsync();
        settings.NewToken = " new-token ";

        // Act
        Assert.Equal("The new token is saved when you click OK.", settings.TokenStatusText);
        await settings.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("new-token", _tokens.Token);
        Assert.True(settings.HasSavedToken);
        Assert.Equal(string.Empty, settings.NewToken);
        await _client.Received(1).SetTokenAsync("new-token", Arg.Any<CancellationToken>());
        Assert.Equal(1, _closed);
    }

    [Fact]
    public async Task GivenAStoppedService_WhenSavingANewToken_ThenItIsStoredForTheUserOnly()
    {
        // Arrange
        _service.Query().Returns(ServiceState.Stopped);
        var settings = await LoadedAsync();
        settings.IntervalMinutes = 0;
        settings.NewToken = "new-token";

        // Act
        await settings.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("new-token", _tokens.Token);
        await _client.DidNotReceiveWithAnyArgs().SetTokenAsync(default!, Arg.Any<CancellationToken>());
        await _client.DidNotReceiveWithAnyArgs().SaveSettingsAsync(default!, Arg.Any<CancellationToken>());
        Assert.Equal(1, _closed);
    }

    [Fact]
    public async Task GivenCredentialManagerFails_WhenSavingANewToken_ThenTheErrorIsShown()
    {
        // Arrange
        var tokens = Substitute.For<ITokenStore>();
        tokens.When(t => t.Write(Arg.Any<string>())).Do(_ => throw new InvalidOperationException("vault locked"));
        var settings = CreateViewModel(tokens);
        await settings.LoadAsync();
        settings.NewToken = "new-token";

        // Act
        await settings.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("Couldn't save the token in Credential Manager: vault locked", settings.ErrorMessage);
        Assert.Equal(0, _closed);
    }

    [Fact]
    public async Task GivenTheServiceRefusesTheToken_WhenSaving_ThenTheErrorIsShownAndTheSettingsAreNotSent()
    {
        // Arrange
        _client.SetTokenAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(PipeResponse.Fail("Credential Manager failed"));
        var settings = await LoadedAsync();
        settings.NewToken = "new-token";

        // Act
        await settings.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("Credential Manager failed", settings.ErrorMessage);
        await _client.DidNotReceiveWithAnyArgs().SaveSettingsAsync(default!, Arg.Any<CancellationToken>());
        Assert.Equal(0, _closed);
    }

    [Fact]
    public async Task GivenTheServiceRefusesTheSettings_WhenSaving_ThenTheErrorIsShown()
    {
        // Arrange
        _client.SaveSettingsAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(PipeResponse.Fail("Only an administrator can change the service's settings."));
        var settings = await LoadedAsync();

        // Act
        await settings.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("Only an administrator can change the service's settings.", settings.ErrorMessage);
        Assert.Equal(0, _closed);
    }

    [Fact]
    public async Task GivenASavedTokenAndARunningService_WhenClearing_ThenBothCopiesAreRemoved()
    {
        // Arrange
        _tokens.Token = "secret";
        var settings = await LoadedAsync();

        // Act
        Assert.True(settings.ClearTokenCommand.CanExecute(null));
        await settings.ClearTokenCommand.ExecuteAsync(null);

        // Assert
        await _client.Received(1).SetTokenAsync(string.Empty, Arg.Any<CancellationToken>());
        Assert.Null(_tokens.Token);
        Assert.False(settings.HasSavedToken);
        Assert.Null(settings.ErrorMessage);
    }

    [Fact]
    public async Task GivenAStoppedService_WhenCheckingClear_ThenItIsUnavailable()
    {
        // Arrange
        _tokens.Token = "secret";
        _service.Query().Returns(ServiceState.Stopped);

        // Act
        var settings = await LoadedAsync();

        // Assert
        Assert.False(settings.ClearTokenCommand.CanExecute(null));
    }

    [Fact]
    public async Task GivenTheServiceRefusesToClear_WhenClearing_ThenTheUsersTokenIsKept()
    {
        // Arrange
        _tokens.Token = "secret";
        _client.SetTokenAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(PipeResponse.Fail("refused"));
        var settings = await LoadedAsync();

        // Act
        await settings.ClearTokenCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("secret", _tokens.Token);
        Assert.Equal("refused", settings.ErrorMessage);
    }

    [Fact]
    public async Task GivenCredentialManagerFails_WhenClearing_ThenTheErrorIsShown()
    {
        // Arrange
        var tokens = Substitute.For<ITokenStore>();
        tokens.Read().Returns("secret");
        tokens.When(t => t.Delete()).Do(_ => throw new InvalidOperationException("vault locked"));
        var settings = CreateViewModel(tokens);
        await settings.LoadAsync();

        // Act
        await settings.ClearTokenCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal("Couldn't remove the token from Credential Manager: vault locked", settings.ErrorMessage);
        Assert.True(settings.HasSavedToken);
    }

    [Fact]
    public void GivenAChosenProgram_WhenBrowsing_ThenThePathIsSet()
    {
        // Arrange
        var settings = CreateViewModel();
        _dialogs.PickProgram("speedtest").Returns(@"D:\speedtest.exe");

        // Act
        settings.BrowseCommand.Execute(null);

        // Assert
        Assert.Equal(@"D:\speedtest.exe", settings.SpeedtestPath);
    }

    [Fact]
    public void GivenTheUserCancels_WhenBrowsing_ThenThePathStays()
    {
        // Arrange
        var settings = CreateViewModel();
        _dialogs.PickProgram(Arg.Any<string>()).Returns((string?)null);

        // Act
        settings.BrowseCommand.Execute(null);

        // Assert
        Assert.Equal("speedtest", settings.SpeedtestPath);
    }

    [Fact]
    public void GivenTheDialog_WhenCancelling_ThenItCloses()
    {
        // Arrange
        var settings = CreateViewModel();

        // Act
        settings.CancelCommand.Execute(null);

        // Assert
        Assert.Equal(1, _closed);
    }

    [Fact]
    public async Task GivenNoCloseListener_WhenSavingOrCancelling_ThenNothingBreaks()
    {
        // Arrange
        var settings = new SettingsViewModel(_service, _client, _store, _tokens, _dialogs);
        await settings.LoadAsync();

        // Act
        var exception = await Record.ExceptionAsync(async () =>
        {
            await settings.SaveCommand.ExecuteAsync(null);
            settings.CancelCommand.Execute(null);
        });

        // Assert
        Assert.Null(exception);
    }

    private PipeResponse Reply(bool canEdit) =>
        new() { Ok = true, Settings = _serviceSettings, Status = new MonitorStatus { CanEditSettings = canEdit } };

    private SettingsViewModel CreateViewModel(ITokenStore? tokens = null)
    {
        var settings = new SettingsViewModel(_service, _client, _store, tokens ?? _tokens, _dialogs);
        settings.CloseRequested += (_, _) => _closed++;
        return settings;
    }

    private async Task<SettingsViewModel> LoadedAsync()
    {
        var settings = CreateViewModel();
        await settings.LoadAsync();
        return settings;
    }
}
