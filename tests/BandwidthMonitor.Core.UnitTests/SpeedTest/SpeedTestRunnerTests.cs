using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Core.SpeedTest;
using Microsoft.Extensions.Time.Testing;

namespace BandwidthMonitor.Core.UnitTests.SpeedTest;

public sealed class SpeedTestRunnerTests
{
    private readonly IProcessRunner _processRunner = Substitute.For<IProcessRunner>();
    private readonly ISpeedTestOutputParser _parser = Substitute.For<ISpeedTestOutputParser>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.Zero));
    private readonly MonitorSettings _settings = new() { SpeedtestPath = @"C:\Tools\speedtest.exe", SpeedtestTimeoutSeconds = 120 };

    public SpeedTestRunnerTests()
    {
        // NSubstitute returns "" from unconfigured string members; the real parser returns null when there is no error line.
        _parser.FindError(Arg.Any<string>()).Returns((string?)null);
    }

    [Fact]
    public async Task GivenTheLicenceIsAccepted_WhenRunning_ThenTheCliGetsJsonAndLicenceArguments()
    {
        // Arrange
        var expected = new SpeedTestResult(_time.GetLocalNow(), 500, 20, null, null);
        Returns(new ProcessResult(0, "output", string.Empty));
        _parser.ParseResult("output", _time.GetLocalNow()).Returns(expected);

        // Act
        var result = await CreateRunner().RunAsync(_settings, TestContext.Current.CancellationToken);

        // Assert
        Assert.Same(expected, result);
        await _processRunner.Received(1).RunAsync(
            @"C:\Tools\speedtest.exe",
            Arg.Is<IReadOnlyList<string>>(a => a.SequenceEqual(new[] { "--format=json", "--accept-license", "--accept-gdpr" })),
            TimeSpan.FromSeconds(120),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenTheLicenceIsNotAccepted_WhenRunning_ThenOnlyTheJsonArgumentIsPassed()
    {
        // Arrange
        Returns(new ProcessResult(0, "output", string.Empty));
        _parser.ParseResult("output", Arg.Any<DateTimeOffset>()).Returns(new SpeedTestResult(_time.GetLocalNow(), 1, 1, null, null));

        // Act
        await CreateRunner().RunAsync(_settings with { AcceptSpeedtestLicense = false }, TestContext.Current.CancellationToken);

        // Assert
        await _processRunner.Received(1).RunAsync(
            Arg.Any<string>(),
            Arg.Is<IReadOnlyList<string>>(a => a.SequenceEqual(new[] { "--format=json" })),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GivenTheProgramCannotStart_WhenRunning_ThenTheFailureSaysToSetTheFullPath()
    {
        // Arrange
        _processRunner.RunAsync(default!, default!, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs<ProcessResult>(_ => throw new ProcessStartException("The system cannot find the file specified."));

        // Act
        var exception = await Assert.ThrowsAsync<SpeedTestException>(() => CreateRunner().RunAsync(_settings, TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("Could not run 'C:\\Tools\\speedtest.exe': The system cannot find the file specified.", exception.Message, StringComparison.Ordinal);
        Assert.Contains("full path in Settings", exception.Message, StringComparison.Ordinal);
        Assert.IsType<ProcessStartException>(exception.InnerException);
    }

    [Fact]
    public async Task GivenTheProgramTimesOut_WhenRunning_ThenTheFailureGivesTheTimeout()
    {
        // Arrange
        _processRunner.RunAsync(default!, default!, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs<ProcessResult>(_ => throw new TimeoutException());

        // Act
        var exception = await Assert.ThrowsAsync<SpeedTestException>(() => CreateRunner().RunAsync(_settings, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("The speed test did not finish within 120 seconds.", exception.Message);
    }

    [Fact]
    public async Task GivenAnErrorLogOnStandardError_WhenRunning_ThenThatMessageIsReported()
    {
        // Arrange
        Returns(new ProcessResult(2, "out", "err"));
        _parser.FindError("err").Returns("Cannot read from socket");

        // Act
        var exception = await Assert.ThrowsAsync<SpeedTestException>(() => CreateRunner().RunAsync(_settings, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("speedtest exited with code 2: Cannot read from socket", exception.Message);
    }

    [Fact]
    public async Task GivenAnErrorLogOnStandardOutput_WhenRunning_ThenThatMessageIsReported()
    {
        // Arrange
        Returns(new ProcessResult(1, "out", "err"));
        _parser.FindError("out").Returns("Limit reached");

        // Act
        var exception = await Assert.ThrowsAsync<SpeedTestException>(() => CreateRunner().RunAsync(_settings, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("speedtest exited with code 1: Limit reached", exception.Message);
    }

    [Fact]
    public async Task GivenPlainErrorText_WhenRunning_ThenTheTextIsReported()
    {
        // Arrange
        Returns(new ProcessResult(1, "out", "  something broke  "));

        // Act
        var exception = await Assert.ThrowsAsync<SpeedTestException>(() => CreateRunner().RunAsync(_settings, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("speedtest exited with code 1: something broke", exception.Message);
    }

    [Fact]
    public async Task GivenOnlyLongPlainOutput_WhenRunning_ThenItIsShortened()
    {
        // Arrange
        Returns(new ProcessResult(1, new string('x', 400), " "));

        // Act
        var exception = await Assert.ThrowsAsync<SpeedTestException>(() => CreateRunner().RunAsync(_settings, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal($"speedtest exited with code 1: {new string('x', 300)}...", exception.Message);
    }

    [Fact]
    public async Task GivenNoOutputAtAll_WhenRunning_ThenNoOutputIsReported()
    {
        // Arrange
        Returns(new ProcessResult(0, string.Empty, string.Empty));

        // Act
        var exception = await Assert.ThrowsAsync<SpeedTestException>(() => CreateRunner().RunAsync(_settings, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("speedtest exited with code 0: no output", exception.Message);
    }

    [Fact]
    public async Task GivenNoSettings_WhenRunning_ThenThrows()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => CreateRunner().RunAsync(null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void GivenEachConstructor_WhenCreatingTheExceptions_ThenTheMessageAndCauseAreKept()
    {
        // Arrange
        var cause = new InvalidOperationException();

        // Act
        Exception[] exceptions =
        [
            new SpeedTestException(), new SpeedTestException("m"), new SpeedTestException("m", cause),
            new ProcessStartException(), new ProcessStartException("m"), new ProcessStartException("m", cause),
        ];

        // Assert
        Assert.All(exceptions.Where((_, i) => i % 3 != 0), e => Assert.Equal("m", e.Message));
        Assert.All(exceptions.Where((_, i) => i % 3 == 2), e => Assert.Same(cause, e.InnerException));
    }

    private void Returns(ProcessResult result) =>
        _processRunner.RunAsync(default!, default!, default, Arg.Any<CancellationToken>()).ReturnsForAnyArgs(result);

    private SpeedTestRunner CreateRunner() => new(_processRunner, _parser, _time);
}
