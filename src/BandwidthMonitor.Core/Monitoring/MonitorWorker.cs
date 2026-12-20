using Microsoft.Extensions.Hosting;

namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// Hosts the <see cref="IMonitorScheduler"/> in the Windows service.
/// </summary>
public sealed class MonitorWorker : BackgroundService
{
    private readonly IMonitorScheduler _scheduler;

    /// <summary>
    /// Initializes a new instance of the <see cref="MonitorWorker"/> class.
    /// </summary>
    /// <param name="scheduler">The schedule to run.</param>
    public MonitorWorker(IMonitorScheduler scheduler)
    {
        _scheduler = scheduler;
    }

    /// <inheritdoc />
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => _scheduler.RunAsync(stoppingToken);
}
