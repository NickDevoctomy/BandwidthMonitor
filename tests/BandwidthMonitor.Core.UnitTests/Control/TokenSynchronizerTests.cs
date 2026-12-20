using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.UnitTests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.Core.UnitTests.Control;

public sealed class TokenSynchronizerTests
{
    private static readonly DateTimeOffset Session = new(2026, 12, 20, 8, 0, 0, TimeSpan.Zero);

    private readonly IControlClient _client = Substitute.For<IControlClient>();
    private readonly InMemoryTokenStore _tokens = new("secret");

    public TokenSynchronizerTests()
    {
        _client.SetTokenAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(new PipeResponse { Ok = true });
    }

    [Fact]
    public async Task GivenANewServiceSession_WhenSyncing_ThenTheUsersTokenIsSentOnce()
    {
        // Arrange
        var synchronizer = CreateSynchronizer();

        // Act
        await synchronizer.SyncAsync(Status(), TestContext.Current.CancellationToken);
        await synchronizer.SyncAsync(Status(), TestContext.Current.CancellationToken);

        // Assert
        await _client.Received(1).SetTokenAsync("secret", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenTheServiceRestarted_WhenSyncing_ThenTheTokenIsSentAgain()
    {
        // Arrange
        var synchronizer = CreateSynchronizer();
        await synchronizer.SyncAsync(Status(), TestContext.Current.CancellationToken);

        // Act
        await synchronizer.SyncAsync(Status(Session.AddHours(1)), TestContext.Current.CancellationToken);

        // Assert
        await _client.Received(2).SetTokenAsync("secret", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenACallerWhoCannotEditSettings_WhenSyncing_ThenNothingIsSent()
    {
        // Act
        await CreateSynchronizer().SyncAsync(Status(canEdit: false), TestContext.Current.CancellationToken);

        // Assert
        await _client.DidNotReceiveWithAnyArgs().SetTokenAsync(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenTheUserHasNoToken_WhenSyncing_ThenNothingIsSentAndTheSessionIsDone()
    {
        // Arrange
        _tokens.Token = null;
        var synchronizer = CreateSynchronizer();
        await synchronizer.SyncAsync(Status(), TestContext.Current.CancellationToken);
        _tokens.Token = "later";

        // Act
        await synchronizer.SyncAsync(Status(), TestContext.Current.CancellationToken);

        // Assert
        await _client.DidNotReceiveWithAnyArgs().SetTokenAsync(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenTheTokenCannotBeRead_WhenSyncing_ThenNothingIsSent()
    {
        // Arrange
        var tokens = Substitute.For<ITokenStore>();
        tokens.Read().Returns(_ => throw new InvalidOperationException());

        // Act
        await new TokenSynchronizer(_client, tokens, NullLogger<TokenSynchronizer>.Instance).SyncAsync(Status(), TestContext.Current.CancellationToken);

        // Assert
        await _client.DidNotReceiveWithAnyArgs().SetTokenAsync(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenTheServiceRefusesTheToken_WhenSyncingAgain_ThenItIsRetried()
    {
        // Arrange
        _client.SetTokenAsync(default!, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(PipeResponse.Fail("busy"), new PipeResponse { Ok = true });
        var synchronizer = CreateSynchronizer();
        await synchronizer.SyncAsync(Status(), TestContext.Current.CancellationToken);

        // Act
        await synchronizer.SyncAsync(Status(), TestContext.Current.CancellationToken);

        // Assert
        await _client.Received(2).SetTokenAsync("secret", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenNoStatus_WhenSyncing_ThenThrows()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => CreateSynchronizer().SyncAsync(null!, TestContext.Current.CancellationToken));
    }

    private static MonitorStatus Status(DateTimeOffset? session = null, bool canEdit = true) =>
        new() { ServiceStartedAt = session ?? Session, CanEditSettings = canEdit };

    private TokenSynchronizer CreateSynchronizer() => new(_client, _tokens, NullLogger<TokenSynchronizer>.Instance);
}
