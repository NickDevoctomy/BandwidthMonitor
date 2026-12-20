using System.Text.Json;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// Default <see cref="IControlClient"/>.
/// </summary>
public sealed class ControlClient : IControlClient
{
    /// <summary>How long one exchange with the service may take.</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    private readonly IControlTransport _transport;
    private readonly JsonSerializerOptions _json;

    /// <summary>
    /// Initializes a new instance of the <see cref="ControlClient"/> class.
    /// </summary>
    /// <param name="transport">The pipe.</param>
    /// <param name="json">The pipe's JSON options.</param>
    public ControlClient(IControlTransport transport, ControlJson json)
    {
        ArgumentNullException.ThrowIfNull(json);

        _transport = transport;
        _json = json.Options;
    }

    /// <inheritdoc />
    public Task<PipeResponse> GetStatusAsync(CancellationToken cancellationToken) =>
        SendAsync(new PipeRequest { Command = ControlCommand.Status }, cancellationToken);

    /// <inheritdoc />
    public Task<PipeResponse> RunNowAsync(CancellationToken cancellationToken) =>
        SendAsync(new PipeRequest { Command = ControlCommand.RunNow }, cancellationToken);

    /// <inheritdoc />
    public Task<PipeResponse> GetSettingsAsync(CancellationToken cancellationToken) =>
        SendAsync(new PipeRequest { Command = ControlCommand.GetSettings }, cancellationToken);

    /// <inheritdoc />
    public Task<PipeResponse> SaveSettingsAsync(MonitorSettings settings, CancellationToken cancellationToken) =>
        SendAsync(new PipeRequest { Command = ControlCommand.SaveSettings, Settings = settings }, cancellationToken);

    /// <inheritdoc />
    public Task<PipeResponse> SetTokenAsync(string token, CancellationToken cancellationToken) =>
        SendAsync(new PipeRequest { Command = ControlCommand.SetToken, Token = token }, cancellationToken);

    private async Task<PipeResponse> SendAsync(PipeRequest request, CancellationToken cancellationToken)
    {
        string line;
        try
        {
            line = await _transport.SendAsync(JsonSerializer.Serialize(request, _json), RequestTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return PipeResponse.Fail($"The service is not responding: {ex.Message}");
        }

        try
        {
            return JsonSerializer.Deserialize<PipeResponse>(line, _json) ?? PipeResponse.Fail("The service sent an empty reply.");
        }
        catch (JsonException)
        {
            return PipeResponse.Fail("The service sent a reply that could not be read.");
        }
    }
}
