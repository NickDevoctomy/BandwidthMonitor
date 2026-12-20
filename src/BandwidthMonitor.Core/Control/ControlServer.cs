using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// The service's end of the control pipe: one request and one response per connection.
/// </summary>
public sealed partial class ControlServer : BackgroundService
{
    /// <summary>How long a client has to send its request and read the response.</summary>
    public static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(10);

    /// <summary>How long to wait before listening again after the pipe could not be created.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly IControlListener _listener;
    private readonly IControlRequestHandler _handler;
    private readonly TimeProvider _time;
    private readonly ILogger<ControlServer> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ControlServer"/> class.
    /// </summary>
    /// <param name="listener">Accepts connections.</param>
    /// <param name="handler">Answers requests.</param>
    /// <param name="time">The clock and timers.</param>
    /// <param name="logger">The logger.</param>
    public ControlServer(IControlListener listener, IControlRequestHandler handler, TimeProvider time, ILogger<ControlServer> logger)
    {
        _listener = listener;
        _handler = handler;
        _time = time;
        _logger = logger;
    }

    /// <summary>Handles one connection: reads the request, answers it and closes the connection.</summary>
    /// <param name="connection">The connection; disposed when done.</param>
    /// <param name="stoppingToken">Stops the exchange when the service stops.</param>
    /// <returns>A task that completes when the connection is closed. It does not fault.</returns>
    public async Task HandleConnectionAsync(IControlConnection connection, CancellationToken stoppingToken)
    {
        ArgumentNullException.ThrowIfNull(connection);

        await using (connection.ConfigureAwait(false))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(ConnectionTimeout);
            try
            {
                var line = await connection.ReadLineAsync(timeout.Token).ConfigureAwait(false);
                if (line is null)
                {
                    return;
                }

                var response = _handler.Handle(line, connection.IsCallerAdministrator());
                await connection.WriteLineAsync(response, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException)
            {
                LogConnectionDropped(ex.Message);
            }
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            IControlConnection connection;
            try
            {
                connection = await _listener.AcceptAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogListenFailed(ex);
                try
                {
                    await Task.Delay(RetryDelay, _time, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            _ = HandleConnectionAsync(connection, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not listen on the control pipe; retrying")]
    private partial void LogListenFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Control pipe connection dropped: {Reason}")]
    private partial void LogConnectionDropped(string reason);
}
