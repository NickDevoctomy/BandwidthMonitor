using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using Microsoft.Extensions.Logging;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// Default <see cref="ITokenSynchronizer"/>. The token is entered in the tray app and stored in the user's Credential
/// Manager, so it can be set while the service is stopped; the service keeps its own copy in LocalSystem's store.
/// </summary>
public sealed partial class TokenSynchronizer : ITokenSynchronizer
{
    private readonly IControlClient _client;
    private readonly ITokenStore _userTokens;
    private readonly ILogger<TokenSynchronizer> _logger;
    private DateTimeOffset? _syncedSession;

    /// <summary>
    /// Initializes a new instance of the <see cref="TokenSynchronizer"/> class.
    /// </summary>
    /// <param name="client">Talks to the service.</param>
    /// <param name="userTokens">The signed-in user's copy of the token.</param>
    /// <param name="logger">The logger.</param>
    public TokenSynchronizer(IControlClient client, ITokenStore userTokens, ILogger<TokenSynchronizer> logger)
    {
        _client = client;
        _userTokens = userTokens;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task SyncAsync(MonitorStatus status, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(status);

        if (!status.CanEditSettings || _syncedSession == status.ServiceStartedAt)
        {
            return;
        }

        string? token;
        try
        {
            token = _userTokens.Read();
        }
#pragma warning disable CA1031 // A Credential Manager failure must not stop the tray app; it is logged.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogReadFailed(ex);
            return;
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            _syncedSession = status.ServiceStartedAt;
            return;
        }

        var response = await _client.SetTokenAsync(token, cancellationToken).ConfigureAwait(false);
        if (response.Ok)
        {
            _syncedSession = status.ServiceStartedAt;
            LogSent();
        }
        else
        {
            LogSendFailed(response.Error);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent the Home Assistant token to the service")]
    private partial void LogSent();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not send the Home Assistant token to the service: {Error}")]
    private partial void LogSendFailed(string? error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not read the Home Assistant token from Credential Manager")]
    private partial void LogReadFailed(Exception exception);
}
