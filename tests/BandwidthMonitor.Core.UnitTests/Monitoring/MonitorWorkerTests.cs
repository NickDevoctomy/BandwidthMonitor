using BandwidthMonitor.Core.Monitoring;

namespace BandwidthMonitor.Core.UnitTests.Monitoring;

public sealed class MonitorWorkerTests
{
    [Fact]
    public async Task GivenAWorker_WhenStarted_ThenItRunsTheScheduleUntilStopped()
    {
        // Arrange
        var scheduler = Substitute.For<IMonitorScheduler>();
        CancellationToken received = default;
        scheduler.RunAsync(Arg.Do<CancellationToken>(t => received = t)).Returns(Task.CompletedTask);
        using var worker = new MonitorWorker(scheduler);

        // Act
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await worker.StopAsync(TestContext.Current.CancellationToken);

        // Assert
        await scheduler.Received(1).RunAsync(Arg.Any<CancellationToken>());
        Assert.True(received.IsCancellationRequested);
    }
}
