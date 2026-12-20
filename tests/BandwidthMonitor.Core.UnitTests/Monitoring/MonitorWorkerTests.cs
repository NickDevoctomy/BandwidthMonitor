using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.UnitTests.TestDoubles;

namespace BandwidthMonitor.Core.UnitTests.Monitoring;

public sealed class MonitorWorkerTests
{
    [Fact]
    public async Task GivenAWorker_WhenStarted_ThenItRunsTheScheduleUntilStopped()
    {
        // Arrange
        var scheduler = Substitute.For<IMonitorScheduler>();
        var running = Task.CompletedTask;
        scheduler.RunAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            running = Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>());
            return running;
        });
        using var worker = new MonitorWorker(scheduler);

        // Act
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await Eventually.WaitUntilAsync(() => scheduler.ReceivedCalls().Any(), "the worker has started the schedule");
        await worker.StopAsync(TestContext.Current.CancellationToken);

        // Assert
        await scheduler.Received(1).RunAsync(Arg.Any<CancellationToken>());
        Assert.True(running.IsCanceled);
    }
}
