using System.Net;
using System.Text.Json;
using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.UnitTests.HomeAssistant;

public sealed class HomeAssistantClientTests : IDisposable
{
    private readonly RecordingHandler _handler = new();
    private readonly IHttpClientFactory _factory = Substitute.For<IHttpClientFactory>();
    private readonly MonitorSettings _settings = new() { HomeAssistantUrl = "http://ha.local:8123/", DownloadEntityId = "input_number.download", UploadEntityId = "input_number.upload" };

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
        Assert.Equal(("input_number.download", 500.5), Read(_handler.Requests[0].Body));
        Assert.Equal(("input_number.upload", 20.25), Read(_handler.Requests[1].Body));
    }

    [Fact]
    public async Task GivenHomeAssistantRefuses_WhenUpdating_ThenTheStatusAndBodyAreReported()
    {
        // Arrange
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized) { ReasonPhrase = "Unauthorized", Content = new StringContent(" 401: Unauthorized ") };

        // Act
        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => new HomeAssistantClient(_factory).UpdateAsync(_settings, "bad", 1, 1, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("input_number.download: HTTP 401 Unauthorized 401: Unauthorized", exception.Message);
        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
        Assert.Single(_handler.Requests);
    }

    [Fact]
    public async Task GivenALongErrorBody_WhenUpdating_ThenItIsShortened()
    {
        // Arrange
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.BadRequest) { ReasonPhrase = "Bad Request", Content = new StringContent(new string('e', 250)) };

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

    [Fact]
    public async Task GivenANumericState_WhenTestingAnEntity_ThenItIsSetToTheSameValue()
    {
        // Arrange
        _handler.Respond = r => r.Method == HttpMethod.Get ? State("""{"entity_id":"input_number.download","state":"512.75"}""") : new HttpResponseMessage(HttpStatusCode.OK);

        // Act
        var value = await new HomeAssistantClient(_factory).TestEntityAsync("http://ha.local:8123/", "secret", "input_number.download", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(512.75, value);
        Assert.Equal(2, _handler.Requests.Count);
        Assert.Equal((HttpMethod.Get, "http://ha.local:8123/api/states/input_number.download", "Bearer secret"), (_handler.Requests[0].Method, _handler.Requests[0].Uri, _handler.Requests[0].Authorization));
        Assert.Equal((HttpMethod.Post, "http://ha.local:8123/api/services/input_number/set_value", "Bearer secret"), (_handler.Requests[1].Method, _handler.Requests[1].Uri, _handler.Requests[1].Authorization));
        Assert.Equal(("input_number.download", 512.75), Read(_handler.Requests[1].Body));
    }

    [Fact]
    public async Task GivenAnUnknownEntity_WhenTestingIt_ThenTheStatusIsReportedAndNothingIsSet()
    {
        // Arrange
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound) { ReasonPhrase = "Not Found", Content = new StringContent("""{"message":"Entity not found."}""") };

        // Act
        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => new HomeAssistantClient(_factory).TestEntityAsync("http://ha.local:8123", "t", "input_number.missing", TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("""input_number.missing: HTTP 404 Not Found {"message":"Entity not found."}""", exception.Message);
        Assert.Single(_handler.Requests);
    }

    [Theory]
    [InlineData("""{"state":"unavailable"}""", "input_number.download: its state is \"unavailable\", not a number.")]
    [InlineData("""{}""", "input_number.download: its state is \"\", not a number.")]
    [InlineData("null", "input_number.download: its state is \"\", not a number.")]
    [InlineData("<html>", "input_number.download: Home Assistant's reply is not an entity state.")]
    public async Task GivenAStateThatIsNotANumber_WhenTestingAnEntity_ThenItIsReportedAndNothingIsSet(string reply, string expected)
    {
        // Arrange
        _handler.Respond = _ => State(reply);

        // Act
        var exception = await Assert.ThrowsAsync<InvalidDataException>(
            () => new HomeAssistantClient(_factory).TestEntityAsync("http://ha.local:8123", "t", "input_number.download", TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(expected, exception.Message);
        Assert.Single(_handler.Requests);
    }

    [Fact]
    public async Task GivenSettingIsRefused_WhenTestingAnEntity_ThenTheStatusIsReported()
    {
        // Arrange
        _handler.Respond = r => r.Method == HttpMethod.Get
            ? State("""{"state":"10"}""")
            : new HttpResponseMessage(HttpStatusCode.BadRequest) { ReasonPhrase = "Bad Request", Content = new StringContent("out of range") };

        // Act
        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => new HomeAssistantClient(_factory).TestEntityAsync("http://ha.local:8123", "t", "input_number.download", TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("input_number.download: HTTP 400 Bad Request out of range", exception.Message);
        Assert.Equal(2, _handler.Requests.Count);
    }

    [Fact]
    public async Task GivenNoUrl_WhenTestingAnEntity_ThenThrows()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => new HomeAssistantClient(_factory).TestEntityAsync(null!, "t", "input_number.download", TestContext.Current.CancellationToken));
    }

    private static HttpResponseMessage State(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private static (string EntityId, double Value) Read(string body)
    {
        using var document = JsonDocument.Parse(body);
        return (document.RootElement.GetProperty("entity_id").GetString()!, document.RootElement.GetProperty("value").GetDouble());
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Uri, string? Authorization, string Body)> Requests { get; } = [];

        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.OK);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), body));
            return Respond(request);
        }
    }
}
