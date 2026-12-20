using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.HomeAssistant;

/// <summary>
/// Default <see cref="IHomeAssistantClient"/>: calls <c>input_number.set_value</c> through the REST API.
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

    /// <inheritdoc />
    public async Task UpdateAsync(MonitorSettings settings, string token, double downloadMbps, double uploadMbps, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        var endpoint = new Uri($"{settings.HomeAssistantUrl.TrimEnd('/')}/api/services/input_number/set_value");
        await SetValueAsync(client, endpoint, token, settings.DownloadEntityId, downloadMbps, cancellationToken).ConfigureAwait(false);
        await SetValueAsync(client, endpoint, token, settings.UploadEntityId, uploadMbps, cancellationToken).ConfigureAwait(false);
    }

    private static async Task SetValueAsync(HttpClient client, Uri endpoint, string token, string entityId, double value, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(new SetValueRequest(entityId, value)),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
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
}
