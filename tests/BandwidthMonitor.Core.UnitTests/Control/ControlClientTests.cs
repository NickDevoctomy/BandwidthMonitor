using System.Text.Json;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.UnitTests.Control;

public sealed class ControlClientTests
{
    private readonly IControlTransport _transport = Substitute.For<IControlTransport>();
    private readonly ControlJson _json = new();
    private PipeRequest? _sent;

    public ControlClientTests()
    {
        _transport.SendAsync(default!, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(call =>
        {
            _sent = JsonSerializer.Deserialize<PipeRequest>(call.Arg<string>(), _json.Options);
            return JsonSerializer.Serialize(new PipeResponse { Ok = true, Status = new MonitorStatus { UploadMbps = 20 } }, _json.Options);
        });
    }

    public static TheoryData<string, ControlCommand> Commands => new()
    {
        { nameof(ControlClient.GetStatusAsync), ControlCommand.Status },
        { nameof(ControlClient.RunNowAsync), ControlCommand.RunNow },
        { nameof(ControlClient.GetSettingsAsync), ControlCommand.GetSettings },
    };

    [Theory]
    [MemberData(nameof(Commands))]
    public async Task GivenACommand_WhenSending_ThenTheRequestAndResponseRoundTrip(string method, ControlCommand expected)
    {
        // Arrange
        var client = CreateClient();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var response = method switch
        {
            nameof(ControlClient.GetStatusAsync) => await client.GetStatusAsync(ct),
            nameof(ControlClient.RunNowAsync) => await client.RunNowAsync(ct),
            _ => await client.GetSettingsAsync(ct),
        };

        // Assert
        Assert.Equal(expected, _sent!.Command);
        Assert.True(response.Ok);
        Assert.Equal(20, response.Status!.UploadMbps);
        await _transport.Received(1).SendAsync(Arg.Any<string>(), ControlClient.RequestTimeout, ct);
    }

    [Fact]
    public async Task GivenSettings_WhenSaving_ThenTheyAreSent()
    {
        // Arrange
        var settings = new MonitorSettings { IntervalMinutes = 15 };

        // Act
        await CreateClient().SaveSettingsAsync(settings, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ControlCommand.SaveSettings, _sent!.Command);
        Assert.Equal(settings, _sent.Settings);
    }

    [Fact]
    public async Task GivenAToken_WhenSettingIt_ThenItIsSent()
    {
        // Act
        await CreateClient().SetTokenAsync("secret", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ControlCommand.SetToken, _sent!.Command);
        Assert.Equal("secret", _sent.Token);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(TimeoutException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public async Task GivenTheServiceIsUnreachable_WhenSending_ThenAFailedResponseIsReturned(Type exceptionType)
    {
        // Arrange
        _transport.SendAsync(default!, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs<string>(_ => throw (Exception)Activator.CreateInstance(exceptionType, "pipe gone")!);

        // Act
        var response = await CreateClient().GetStatusAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.False(response.Ok);
        Assert.Equal("The service is not responding: pipe gone", response.Error);
    }

    [Theory]
    [InlineData("null", "The service sent an empty reply.")]
    [InlineData("{ broken", "The service sent a reply that could not be read.")]
    public async Task GivenABadReply_WhenSending_ThenAFailedResponseIsReturned(string reply, string expected)
    {
        // Arrange
        _transport.SendAsync(default!, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(reply);

        // Act
        var response = await CreateClient().GetStatusAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, response.Error);
    }

    [Fact]
    public void GivenNoJsonOptions_WhenCreating_ThenThrows()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => new ControlClient(_transport, null!));
    }

    private ControlClient CreateClient() => new(_transport, _json);
}
