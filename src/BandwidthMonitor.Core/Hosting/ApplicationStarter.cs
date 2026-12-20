using Microsoft.Extensions.Logging;

namespace BandwidthMonitor.Core.Hosting;

/// <summary>
/// Default <see cref="IApplicationStarter"/>.
/// </summary>
public sealed partial class ApplicationStarter : IApplicationStarter
{
    private readonly IEnumerable<IStartable> _startables;
    private readonly ILogger<ApplicationStarter> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationStarter"/> class.
    /// </summary>
    /// <param name="startables">The services to start.</param>
    /// <param name="logger">The logger.</param>
    public ApplicationStarter(IEnumerable<IStartable> startables, ILogger<ApplicationStarter> logger)
    {
        _startables = startables;
        _logger = logger;
    }

    /// <inheritdoc />
    public void StartAll()
    {
        foreach (var startable in _startables)
        {
            LogStarting(startable.GetType().Name);
            startable.Start();
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Starting {Service}")]
    private partial void LogStarting(string service);
}
