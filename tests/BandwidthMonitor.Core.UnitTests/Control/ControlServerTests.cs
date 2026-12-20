using BandwidthMonitor.Core.Control;
using BandwidthMonitor.UnitTests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.Core.UnitTests.Control;

public sealed class ControlServerTests
{
    private readonly IControlListener _listener = Substitute.For<IControlListener>();
    private readonly IControlRequestHandler _handler = Substitute.For<IControlRequestHandler>();
    private readonly CountingTimeProvider _time = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenARequest_WhenHandlingTheConnection_ThenTheResponseIsWrittenAndTheConnectionClosed(bool isAdministrator)
    {
        // Arrange
        var connection = Substitute.For<IControlConnection>();
        connection.ReadLineAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs("request");
        connection.IsCallerAdministrator().Returns(isAdministrator);
        _handler.Handle("request", isAdministrator).Returns("response");

        // Act
        await CreateServer().HandleConnectionAsync(connection, TestContext.Current.CancellationToken);

        // Assert
        await connection.Received(1).WriteLineAsync("response", Arg.Any<CancellationToken>());
        await connection.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task GivenTheClientClosesWithoutARequest_WhenHandlingTheConnection_ThenNothingIsHandled()
    {
        // Arrange
        var connection = Substitute.For<IControlConnection>();
        connection.ReadLineAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs((string?)null);

        // Act
        await CreateServer().HandleConnectionAsync(connection, TestContext.Current.CancellationToken);

        // Assert
        _handler.DidNotReceiveWithAnyArgs().Handle(default!, default);
        await connection.Received(1).DisposeAsync();
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(OperationCanceledException))]
    public async Task GivenTheConnectionDrops_WhenHandlingIt_ThenTheErrorIsSwallowed(Type exceptionType)
    {
        // Arrange
        var connection = Substitute.For<IControlConnection>();
        connection.ReadLineAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs<string?>(_ => throw (Exception)Activator.CreateInstance(exceptionType)!);

        // Act
        var exception = await Record.ExceptionAsync(() => CreateServer().HandleConnectionAsync(connection, TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(exception);
        await connection.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task GivenNoConnection_WhenHandling_ThenThrows()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => CreateServer().HandleConnectionAsync(null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GivenARunningServer_WhenAClientConnects_ThenItIsAnsweredAndTheServerKeepsListening()
    {
        // Arrange
        var connection = Substitute.For<IControlConnection>();
        connection.ReadLineAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs("request");
        _handler.Handle("request", false).Returns("response");
        var accepts = 0;
        _listener.AcceptAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs(call =>
            Interlocked.Increment(ref accepts) == 1
                ? Task.FromResult(connection)
                : Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>()).ContinueWith<IControlConnection>(_ => throw new OperationCanceledException(), TaskScheduler.Default));
        using var server = CreateServer();

        // Act
        await server.StartAsync(TestContext.Current.CancellationToken);
        await Eventually.WaitUntilAsync(() => Volatile.Read(ref accepts) >= 2, "the server is listening again");
        await server.StopAsync(TestContext.Current.CancellationToken);

        // Assert
        await connection.Received(1).WriteLineAsync("response", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public async Task GivenThePipeCannotBeCreated_WhenRunning_ThenTheServerRetriesAfterADelay(Type exceptionType)
    {
        // Arrange
        var accepts = 0;
        _listener.AcceptAsync(Arg.Any<CancellationToken>()).ReturnsForAnyArgs<IControlConnection>(_ =>
        {
            Interlocked.Increment(ref accepts);
            throw (Exception)Activator.CreateInstance(exceptionType)!;
        });
        using var server = CreateServer();

        // Act
        await server.StartAsync(TestContext.Current.CancellationToken);
        await Eventually.WaitUntilAsync(() => _time.TimersCreated >= 1, "the server is waiting to retry");
        _time.Advance(ControlServer.RetryDelay);
        await Eventually.WaitUntilAsync(() => Volatile.Read(ref accepts) >= 2, "the server has retried");
        await server.StopAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(accepts >= 2);
    }

    private ControlServer CreateServer() => new(_listener, _handler, _time, NullLogger<ControlServer>.Instance);
}
