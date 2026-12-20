using System.Net;
using System.Text.Json;
using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.UnitTests.HomeAssistant;

public sealed class HomeAssistantClientTests : IDisposable
{
    private readonly RecordingHandler _handler = new();
    private readonly IHttpClientFactory _factory = Substitute.For<IHttpClientFactory>();
    private readonly MonitorSettings _settings = new() { HomeAssistantUrl = "http://ha.local:8123/" };

    public HomeAssistantClientTests()
    {
        _factory.CreateClient(HomeAssistantClient.HttpClientName).Returns(_ => new HttpClient(_handler, disposeHandler: false));
    }

    public void Dispose() => _handler.Dispose();

    [Fact]
    public async Task GivenHomeAssistantAccepts_WhenUpdating_ThenBothEntitiesAreSetWithTheToken()
    {
        // Act
        await new HomeAssistantClient(_factory).UpdateAsync(_settings, "secret", 500.5, 20.25, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, _handler.Requests.Count);
        Assert.All(_handler.Requests, r =>
        {
            Assert.Equal(HttpMethod.Post, r.Method);
            Assert.Equal("http://ha.local:8123/api/services/input_number/set_value", r.Uri);
            Assert.Equal("Bearer secret", r.Authorization);
        });
        Assert.Equal(("input_number.nickpc_download_mbps", 500.5), Read(_handler.Requests[0].Body));
        Assert.Equal(("input_number.nickpc_upload_mbps", 20.25), Read(_handler.Requests[1].Body));
    }

    [Fact]
    public async Task GivenHomeAssistantRefuses_WhenUpdating_ThenTheStatusAndBodyAreReported()
    {
        // Arrange
        _handler.Respond = () => new HttpResponseMessage(HttpStatusCode.Unauthorized) { ReasonPhrase = "Unauthorized", Content = new StringContent(" 401: Unauthorized ") };

        // Act
        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => new HomeAssistantClient(_factory).UpdateAsync(_settings, "bad", 1, 1, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("input_number.nickpc_download_mbps: HTTP 401 Unauthorized 401: Unauthorized", exception.Message);
        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
        Assert.Single(_handler.Requests);
    }

    [Fact]
    public async Task GivenALongErrorBody_WhenUpdating_ThenItIsShortened()
    {
        // Arrange
        _handler.Respond = () => new HttpResponseMessage(HttpStatusCode.BadRequest) { ReasonPhrase = "Bad Request", Content = new StringContent(new string('e', 250)) };

        // Act
        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => new HomeAssistantClient(_factory).UpdateAsync(_settings, "t", 1, 1, TestContext.Current.CancellationToken));

        // Assert
        Assert.EndsWith(new string('e', 200) + "...", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenNoSettings_WhenUpdating_ThenThrows()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => new HomeAssistantClient(_factory).UpdateAsync(null!, "t", 1, 1, TestContext.Current.CancellationToken));
    }

    private static (string EntityId, double Value) Read(string body)
    {
        using var document = JsonDocument.Parse(body);
        return (document.RootElement.GetProperty("entity_id").GetString()!, document.RootElement.GetProperty("value").GetDouble());
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Uri, string? Authorization, string Body)> Requests { get; } = [];

        public Func<HttpResponseMessage> Respond { get; set; } = () => new HttpResponseMessage(HttpStatusCode.OK);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), body));
            return Respond();
        }
    }
}
