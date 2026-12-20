using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Core.SpeedTest;
using BandwidthMonitor.UnitTests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.Core.UnitTests.Monitoring;

public sealed class TestCycleTests
{
    private static readonly SpeedTestResult Result = new(new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.Zero), 500, 20, 12, "server");

    private readonly ISettingsProvider _settings = Substitute.For<ISettingsProvider>();
    private readonly IMonitorState _state = Substitute.For<IMonitorState>();
    private readonly ISpeedTestRunner _runner = Substitute.For<ISpeedTestRunner>();
    private readonly IHomeAssistantClient _homeAssistant = Substitute.For<IHomeAssistantClient>();
    private readonly InMemoryTokenStore _tokens = new("token");
    private readonly MonitorSettings _configured = new() { HomeAssistantUrl = "http://ha.local:8123", DownloadEntityId = "input_number.download", UploadEntityId = "input_number.upload" };

    public TestCycleTests()
    {
        _settings.Current.Returns(_configured);
        _runner.RunAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(Result);
    }

    [Fact]
    public async Task GivenASuccessfulTest_WhenRunning_ThenTheResultIsRecordedAndSentToHomeAssistant()
    {
        // Act
        await CreateCycle().RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Received.InOrder(() =>
        {
            _state.TestRunning = true;
            _state.SetNextTest(null);
            _state.RecordSuccess(Result);
            _homeAssistant.UpdateAsync(_configured, "token", 500, 20, Arg.Any<CancellationToken>());
            _state.SetHomeAssistantError(null);
            _state.TestRunning = false;
        });
    }

    [Theory]
    [InlineData("", "token")]
    [InlineData("http://ha.local:8123", null)]
    [InlineData("http://ha.local:8123", " ")]
    public async Task GivenHomeAssistantIsNotSetUp_WhenRunning_ThenNothingIsSent(string url, string? token)
    {
        // Arrange
        _settings.Current.Returns(_configured with { HomeAssistantUrl = url });
        _tokens.Token = token;

        // Act
        await CreateCycle().RunAsync(TestContext.Current.CancellationToken);

        // Assert
        await _homeAssistant.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default!, default, default, Arg.Any<CancellationToken>());
        _state.Received(1).SetHomeAssistantError(null);
    }

    [Fact]
    public async Task GivenTheTokenCannotBeRead_WhenRunning_ThenNothingIsSent()
    {
        // Arrange
        var tokens = Substitute.For<ITokenStore>();
        tokens.Read().Returns(_ => throw new InvalidOperationException("Element not found"));

        // Act
        await CreateCycle(tokens).RunAsync(TestContext.Current.CancellationToken);

        // Assert
        await _homeAssistant.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default!, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenHomeAssistantRefuses_WhenRunning_ThenTheErrorIsRecorded()
    {
        // Arrange
        _homeAssistant.UpdateAsync(default!, default!, default, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(_ => throw new HttpRequestException("HTTP 401"));

        // Act
        await CreateCycle().RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _state.Received(1).SetHomeAssistantError("HTTP 401");
        _state.Received(1).TestRunning = false;
    }

    [Fact]
    public async Task GivenHomeAssistantTimesOut_WhenRunning_ThenTheErrorIsRecorded()
    {
        // Arrange
        _homeAssistant.UpdateAsync(default!, default!, default, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(_ => throw new TaskCanceledException("timed out"));

        // Act
        await CreateCycle().RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _state.Received(1).SetHomeAssistantError("timed out");
    }

    [Fact]
    public async Task GivenTheServiceStopsDuringTheHomeAssistantUpdate_WhenRunning_ThenItEndsQuietly()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        _homeAssistant.UpdateAsync(default!, default!, default, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(_ =>
        {
            cts.Cancel();
            throw new TaskCanceledException();
        });

        // Act
        await CreateCycle().RunAsync(cts.Token);

        // Assert
        _state.DidNotReceive().SetHomeAssistantError(Arg.Is<string?>(e => e != null));
        _state.Received(1).TestRunning = false;
    }

    [Fact]
    public async Task GivenTheTestFails_WhenRunning_ThenTheFailureIsRecorded()
    {
        // Arrange
        _runner.RunAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs<SpeedTestResult>(_ => throw new SpeedTestException("no network"));

        // Act
        await CreateCycle().RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _state.Received(1).RecordFailure("no network");
        _state.Received(1).TestRunning = false;
        await _homeAssistant.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default!, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenTheServiceStopsDuringTheTest_WhenRunning_ThenNoFailureIsRecorded()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _runner.RunAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs<SpeedTestResult>(_ => throw new OperationCanceledException());

        // Act
        await CreateCycle().RunAsync(cts.Token);

        // Assert
        _state.DidNotReceiveWithAnyArgs().RecordFailure(default!);
        _state.Received(1).TestRunning = false;
    }

    private TestCycle CreateCycle(ITokenStore? tokens = null) =>
        new(_settings, _state, _runner, _homeAssistant, tokens ?? _tokens, NullLogger<TestCycle>.Instance);
}
