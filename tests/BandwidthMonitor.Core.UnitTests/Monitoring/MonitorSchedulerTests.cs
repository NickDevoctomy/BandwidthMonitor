using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.UnitTests.TestDoubles;

namespace BandwidthMonitor.Core.UnitTests.Monitoring;

public sealed class MonitorSchedulerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private readonly ISettingsProvider _settings = Substitute.For<ISettingsProvider>();
    private readonly IMonitorState _state = Substitute.For<IMonitorState>();
    private readonly ITestCycle _cycle = Substitute.For<ITestCycle>();
    private readonly CountingTimeProvider _time = new(Now);
    private readonly CancellationTokenSource _stop = new();
    private int _cycles;

    public MonitorSchedulerTests()
    {
        _settings.Current.Returns(new MonitorSettings());
        _cycle.RunAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs(_ =>
        {
            Interlocked.Increment(ref _cycles);
            return Task.CompletedTask;
        });
    }

    public void Dispose() => _stop.Dispose();

    [Fact]
    public async Task GivenRunOnStart_WhenStarted_ThenATestRunsAtOnceAndTheNextIsOneIntervalLater()
    {
        // Arrange
        using var scheduler = CreateScheduler();

        // Act
        var run = scheduler.RunAsync(_stop.Token);
        await WaitForTimersAsync(1);

        // Assert
        Assert.Equal(1, _cycles);
        _state.Received(1).SetNextTest(Now);
        _state.Received(1).SetNextTest(Now.AddMinutes(30));
        _time.Advance(TimeSpan.FromMinutes(30));
        await WaitForCyclesAsync(2);
        await StopAsync(run);
    }

    [Fact]
    public async Task GivenRunOnStartOff_WhenStarted_ThenTheFirstTestWaitsOneInterval()
    {
        // Arrange
        _settings.Current.Returns(new MonitorSettings { RunOnStart = false });
        using var scheduler = CreateScheduler();

        // Act
        var run = scheduler.RunAsync(_stop.Token);
        await WaitForTimersAsync(1);
        _time.Advance(TimeSpan.FromMinutes(29));

        // Assert
        Assert.Equal(0, _cycles);
        _time.Advance(TimeSpan.FromMinutes(1));
        await WaitForCyclesAsync(1);
        await StopAsync(run);
    }

    [Fact]
    public async Task GivenAWaitingScheduler_WhenATestIsRequested_ThenItRunsAtOnce()
    {
        // Arrange
        _settings.Current.Returns(new MonitorSettings { RunOnStart = false });
        using var scheduler = CreateScheduler();
        var run = scheduler.RunAsync(_stop.Token);
        await WaitForTimersAsync(1);

        // Act
        var accepted = scheduler.RequestRun();

        // Assert
        Assert.True(accepted);
        await WaitForCyclesAsync(1);
        await StopAsync(run);
    }

    [Fact]
    public void GivenATestRunning_WhenATestIsRequested_ThenItIsRefused()
    {
        // Arrange
        _state.TestRunning.Returns(true);
        using var scheduler = CreateScheduler();

        // Act
        var accepted = scheduler.RequestRun();

        // Assert
        Assert.False(accepted);
    }

    [Fact]
    public async Task GivenAWaitingScheduler_WhenTheIntervalChanges_ThenTheNextTestIsRetimedFromTheLastStart()
    {
        // Arrange
        using var scheduler = CreateScheduler();
        var run = scheduler.RunAsync(_stop.Token);
        await WaitForTimersAsync(1);
        _time.Advance(TimeSpan.FromMinutes(5));

        // Act
        _settings.Current.Returns(new MonitorSettings { IntervalMinutes = 10 });
        _settings.Changed += Raise.Event();
        await WaitForTimersAsync(2);

        // Assert
        _state.Received(1).SetNextTest(Now.AddMinutes(10));
        _time.Advance(TimeSpan.FromMinutes(5));
        await WaitForCyclesAsync(2);
        await StopAsync(run);
    }

    [Fact]
    public async Task GivenNoTestYet_WhenTheIntervalChanges_ThenTheNextTestIsOneNewIntervalFromNow()
    {
        // Arrange
        _settings.Current.Returns(new MonitorSettings { RunOnStart = false });
        using var scheduler = CreateScheduler();
        var run = scheduler.RunAsync(_stop.Token);
        await WaitForTimersAsync(1);
        _time.Advance(TimeSpan.FromMinutes(5));

        // Act
        _settings.Current.Returns(new MonitorSettings { RunOnStart = false, IntervalMinutes = 10 });
        _settings.Changed += Raise.Event();
        await WaitForTimersAsync(2);

        // Assert
        _state.Received(1).SetNextTest(Now.AddMinutes(15));
        await StopAsync(run);
    }

    [Fact]
    public async Task GivenRequestsDuringATest_WhenItFinishes_ThenTheyAreDropped()
    {
        // Arrange
        var release = new TaskCompletionSource();
        _cycle.RunAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs(_ =>
        {
            Interlocked.Increment(ref _cycles);
            return release.Task;
        });
        using var scheduler = CreateScheduler();
        var run = scheduler.RunAsync(_stop.Token);
        await WaitForCyclesAsync(1);

        // Act
        scheduler.RequestRun();
        _settings.Changed += Raise.Event();
        release.SetResult();
        await WaitForTimersAsync(1);

        // Assert
        Assert.Equal(1, _cycles);
        _state.Received(1).SetNextTest(Now.AddMinutes(30));
        await StopAsync(run);
    }

    [Fact]
    public async Task GivenATestLongerThanTheInterval_WhenItFinishes_ThenTheNextIsOneIntervalFromNow()
    {
        // Arrange
        _cycle.RunAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs(_ =>
        {
            Interlocked.Increment(ref _cycles);
            _time.Advance(TimeSpan.FromMinutes(40));
            return Task.CompletedTask;
        });
        using var scheduler = CreateScheduler();

        // Act
        var run = scheduler.RunAsync(_stop.Token);
        await WaitForTimersAsync(1);

        // Assert
        _state.Received(1).SetNextTest(Now.AddMinutes(70));
        await StopAsync(run);
    }

    [Fact]
    public async Task GivenAStopRequestDuringATest_WhenItFinishes_ThenTheScheduleEnds()
    {
        // Arrange
        _cycle.RunAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs(_ =>
        {
            Interlocked.Increment(ref _cycles);
            _stop.Cancel();
            return Task.CompletedTask;
        });
        using var scheduler = CreateScheduler();

        // Act
        await scheduler.RunAsync(_stop.Token);

        // Assert
        Assert.Equal(1, _cycles);
        Assert.Equal(0, _time.TimersCreated);
    }

    [Fact]
    public void GivenAScheduler_WhenDisposed_ThenItStopsListeningForSettingsChanges()
    {
        // Arrange
        var scheduler = CreateScheduler();

        // Act
        scheduler.Dispose();

        // Assert
        _settings.Received(1).Changed -= Arg.Any<EventHandler>();
    }

    private MonitorScheduler CreateScheduler() => new(_settings, _state, _cycle, _time);

    private Task WaitForTimersAsync(int count) =>
        Eventually.WaitUntilAsync(() => _time.TimersCreated >= count, $"the scheduler has started {count} wait(s)");

    private Task WaitForCyclesAsync(int count) =>
        Eventually.WaitUntilAsync(() => Volatile.Read(ref _cycles) >= count, $"{count} test(s) have run");

    private async Task StopAsync(Task run)
    {
        await _stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }
}
