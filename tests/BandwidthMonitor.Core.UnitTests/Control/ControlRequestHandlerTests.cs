using System.Text.Json;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.UnitTests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.Core.UnitTests.Control;

public sealed class ControlRequestHandlerTests
{
    private readonly ISettingsProvider _settings = Substitute.For<ISettingsProvider>();
    private readonly IMonitorState _state = Substitute.For<IMonitorState>();
    private readonly IMonitorScheduler _scheduler = Substitute.For<IMonitorScheduler>();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly ControlJson _json = new();
    private readonly MonitorSettings _current = new() { HomeAssistantUrl = "http://ha.local:8123", DownloadEntityId = "input_number.download", UploadEntityId = "input_number.upload" };

    public ControlRequestHandlerTests()
    {
        _settings.Current.Returns(_current);
        _state.Snapshot().Returns(_ => new MonitorStatus { DownloadMbps = 500 });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GivenAStatusRequest_WhenHandling_ThenTheStatusAndCallerRightsAreReturned(bool isAdministrator)
    {
        // Arrange
        _tokens.Token = "token";

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.Status }, isAdministrator);

        // Assert
        Assert.True(response.Ok);
        Assert.Equal(500, response.Status!.DownloadMbps);
        Assert.True(response.Status.HasToken);
        Assert.True(response.Status.HasHomeAssistantUrl);
        Assert.Equal(isAdministrator, response.Status.CanEditSettings);
        Assert.Null(response.Settings);
    }

    [Fact]
    public void GivenNoTokenAndNoUrl_WhenHandlingAStatusRequest_ThenBothAreReportedMissing()
    {
        // Arrange
        _settings.Current.Returns(new MonitorSettings());

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.Status }, false);

        // Assert
        Assert.False(response.Status!.HasToken);
        Assert.False(response.Status.HasHomeAssistantUrl);
    }

    [Fact]
    public void GivenTheTokenCannotBeRead_WhenHandlingAStatusRequest_ThenThereIsNoToken()
    {
        // Arrange
        var tokens = Substitute.For<ITokenStore>();
        tokens.Read().Returns(_ => throw new InvalidOperationException());

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.Status }, false, tokens);

        // Assert
        Assert.True(response.Ok);
        Assert.False(response.Status!.HasToken);
    }

    [Fact]
    public void GivenARunRequest_WhenTheSchedulerAccepts_ThenItSucceeds()
    {
        // Arrange
        _scheduler.RequestRun().Returns(true);

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.RunNow }, false);

        // Assert
        Assert.True(response.Ok);
        _scheduler.Received(1).RequestRun();
    }

    [Fact]
    public void GivenARunRequest_WhenATestIsAlreadyRunning_ThenItFails()
    {
        // Arrange
        _scheduler.RequestRun().Returns(false);

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.RunNow }, false);

        // Assert
        Assert.False(response.Ok);
        Assert.Equal("A speed test is already running.", response.Error);
    }

    [Fact]
    public void GivenASettingsRequest_WhenHandling_ThenTheCurrentSettingsAreReturned()
    {
        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.GetSettings }, false);

        // Assert
        Assert.True(response.Ok);
        Assert.Equal(_current, response.Settings);
    }

    [Fact]
    public void GivenAnAdministrator_WhenSavingValidSettings_ThenTheyAreNormalizedAndSaved()
    {
        // Arrange
        var sent = _current with { IntervalMinutes = 15, HomeAssistantUrl = "http://ha.local:8123/" };

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SaveSettings, Settings = sent }, true);

        // Assert
        Assert.True(response.Ok);
        var expected = _current with { IntervalMinutes = 15 };
        _settings.Received(1).Save(expected);
        Assert.Equal(expected, response.Settings);
    }

    [Fact]
    public void GivenANonAdministrator_WhenSavingSettings_ThenItIsRefused()
    {
        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SaveSettings, Settings = _current }, false);

        // Assert
        Assert.False(response.Ok);
        Assert.Equal("Only an administrator can change the service's settings.", response.Error);
        _settings.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public void GivenNoSettings_WhenSaving_ThenItFails()
    {
        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SaveSettings }, true);

        // Assert
        Assert.Equal("No settings were sent.", response.Error);
    }

    [Fact]
    public void GivenInvalidSettings_WhenSaving_ThenTheProblemIsReported()
    {
        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SaveSettings, Settings = _current with { IntervalMinutes = 0 } }, true);

        // Assert
        Assert.Equal("The test interval must be between 1 and 1440 minutes.", response.Error);
        _settings.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void GivenTheSettingsCannotBeWritten_WhenSaving_ThenTheErrorIsReported(Type exceptionType)
    {
        // Arrange
        _settings.When(s => s.Save(Arg.Any<MonitorSettings>())).Do(_ => throw (Exception)Activator.CreateInstance(exceptionType, "denied")!);

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SaveSettings, Settings = _current }, true);

        // Assert
        Assert.Equal("Could not save the settings: denied", response.Error);
    }

    [Fact]
    public void GivenAnAdministrator_WhenSettingAToken_ThenItIsStoredTrimmed()
    {
        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SetToken, Token = " secret " }, true);

        // Assert
        Assert.True(response.Ok);
        Assert.Equal("secret", _tokens.Token);
        Assert.True(response.Status!.HasToken);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void GivenAnAdministrator_WhenSettingAnEmptyToken_ThenTheTokenIsCleared(string? token)
    {
        // Arrange
        _tokens.Token = "old";

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SetToken, Token = token }, true);

        // Assert
        Assert.True(response.Ok);
        Assert.Null(_tokens.Token);
    }

    [Fact]
    public void GivenANonAdministrator_WhenSettingAToken_ThenItIsRefused()
    {
        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SetToken, Token = "secret" }, false);

        // Assert
        Assert.False(response.Ok);
        Assert.Null(_tokens.Token);
    }

    [Fact]
    public void GivenCredentialManagerFails_WhenSettingAToken_ThenTheErrorIsReported()
    {
        // Arrange
        var tokens = Substitute.For<ITokenStore>();
        tokens.When(t => t.Write(Arg.Any<string>())).Do(_ => throw new InvalidOperationException("access denied"));

        // Act
        var response = Handle(new PipeRequest { Command = ControlCommand.SetToken, Token = "secret" }, true, tokens);

        // Assert
        Assert.Equal("Could not store the token in Credential Manager: access denied", response.Error);
    }

    [Fact]
    public void GivenAnUnknownCommandNumber_WhenHandling_ThenItFails()
    {
        // Act
        var response = Read(CreateHandler().Handle("""{"command":99}""", true));

        // Assert
        Assert.Equal("Unknown command '99'.", response.Error);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"command":"Explode"}""")]
    [InlineData("null")]
    public void GivenAnUnreadableRequest_WhenHandling_ThenItFails(string line)
    {
        // Act
        var response = Read(CreateHandler().Handle(line, true));

        // Assert
        Assert.Equal("The request is not valid.", response.Error);
    }

    [Fact]
    public void GivenAnOversizedRequest_WhenHandling_ThenItIsRefusedUnread()
    {
        // Act
        var response = Read(CreateHandler().Handle(new string(' ', ControlRequestHandler.MaxRequestLength + 1), true));

        // Assert
        Assert.Equal("The request is too large.", response.Error);
    }

    [Fact]
    public void GivenNoRequestLine_WhenHandling_ThenThrows()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => CreateHandler().Handle(null!, true));
    }

    [Fact]
    public void GivenNoJsonOptions_WhenCreating_ThenThrows()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => new ControlRequestHandler(_settings, _state, _scheduler, _tokens, null!, NullLogger<ControlRequestHandler>.Instance));
    }

    private ControlRequestHandler CreateHandler(ITokenStore? tokens = null) =>
        new(_settings, _state, _scheduler, tokens ?? _tokens, _json, NullLogger<ControlRequestHandler>.Instance);

    private PipeResponse Handle(PipeRequest request, bool isAdministrator, ITokenStore? tokens = null) =>
        Read(CreateHandler(tokens).Handle(JsonSerializer.Serialize(request, _json.Options), isAdministrator));

    private PipeResponse Read(string line) => JsonSerializer.Deserialize<PipeResponse>(line, _json.Options)!;
}
