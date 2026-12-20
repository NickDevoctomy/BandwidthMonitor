using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.HomeAssistant;

/// <summary>
/// Default <see cref="IHomeAssistantClient"/>: reads entity states and calls <c>input_number.set_value</c> through the
/// REST API.
/// </summary>
public sealed class HomeAssistantClient : IHomeAssistantClient
{
    /// <summary>The name of the <see cref="HttpClient"/> this client uses.</summary>
    public const string HttpClientName = "HomeAssistant";

    private const int MaxBodyLength = 200;

    private readonly IHttpClientFactory _httpClientFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="HomeAssistantClient"/> class.
    /// </summary>
    /// <param name="httpClientFactory">Creates the HTTP client.</param>
    public HomeAssistantClient(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    /// <summary>Gets how long one request may take.</summary>
    public static TimeSpan RequestTimeout { get; } = TimeSpan.FromSeconds(30);

    /// <inheritdoc />
    public async Task UpdateAsync(MonitorSettings settings, string token, double downloadMbps, double uploadMbps, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        var endpoint = SetValueEndpoint(settings.HomeAssistantUrl);
        await SetValueAsync(client, endpoint, token, settings.DownloadEntityId, downloadMbps, cancellationToken).ConfigureAwait(false);
        await SetValueAsync(client, endpoint, token, settings.UploadEntityId, uploadMbps, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<double> TestEntityAsync(string homeAssistantUrl, string token, string entityId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(homeAssistantUrl);

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"{homeAssistantUrl.TrimEnd('/')}/api/states/{Uri.EscapeDataString(entityId)}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        string? state;
        using (var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false))
        {
            await EnsureSuccessAsync(response, entityId, cancellationToken).ConfigureAwait(false);
            state = await ReadStateAsync(response, entityId, cancellationToken).ConfigureAwait(false);
        }

        if (!double.TryParse(state, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            throw new InvalidDataException($"{entityId}: its state is \"{state}\", not a number.");
        }

        await SetValueAsync(client, SetValueEndpoint(homeAssistantUrl), token, entityId, value, cancellationToken).ConfigureAwait(false);
        return value;
    }

    private static Uri SetValueEndpoint(string homeAssistantUrl) => new($"{homeAssistantUrl.TrimEnd('/')}/api/services/input_number/set_value");

    private static async Task<string?> ReadStateAsync(HttpResponseMessage response, string entityId, CancellationToken cancellationToken)
    {
        try
        {
            var entity = await response.Content.ReadFromJsonAsync<EntityState>(cancellationToken).ConfigureAwait(false);
            return entity?.State;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{entityId}: Home Assistant's reply is not an entity state.", ex);
        }
    }

    private static async Task SetValueAsync(HttpClient client, Uri endpoint, string token, string entityId, double value, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(new SetValueRequest(entityId, value)),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, entityId, cancellationToken).ConfigureAwait(false);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string entityId, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = (await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)).Trim();
        if (body.Length > MaxBodyLength)
        {
            body = string.Concat(body.AsSpan(0, MaxBodyLength), "...");
        }

        throw new HttpRequestException(
            string.Create(CultureInfo.InvariantCulture, $"{entityId}: HTTP {(int)response.StatusCode} {response.ReasonPhrase} {body}").Trim(),
            inner: null,
            response.StatusCode);
    }

    private sealed record SetValueRequest(
        [property: System.Text.Json.Serialization.JsonPropertyName("entity_id")] string EntityId,
        [property: System.Text.Json.Serialization.JsonPropertyName("value")] double Value);

    private sealed record EntityState(
        [property: System.Text.Json.Serialization.JsonPropertyName("state")] string? State);
}
