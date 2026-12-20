using BandwidthMonitor.Core.SpeedTest;

namespace BandwidthMonitor.Core.UnitTests.SpeedTest;

public sealed class SpeedTestOutputParserTests
{
    private const string ResultLine =
        """{"type":"result","ping":{"jitter":0.5,"latency":12.25},"download":{"bandwidth":62500000,"bytes":1},"upload":{"bandwidth":2500000,"bytes":1},"server":{"name":"Example ISP"}}""";

    private static readonly DateTimeOffset Started = new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero);

    private readonly SpeedTestOutputParser _parser = new();

    public static TheoryData<string> IncompleteResults => new()
    {
        string.Empty,
        """{"type":"result"}""",
        """{"type":"result","download":{"bandwidth":1}}""",
        """{"type":"result","download":5,"upload":{"bandwidth":1}}""",
        """{"type":"result","download":{"bytes":1},"upload":{"bandwidth":1}}""",
        """{"type":5,"download":{"bandwidth":1},"upload":{"bandwidth":1}}""",
    };

    [Fact]
    public void GivenAResultLine_WhenParsing_ThenSpeedsAreInMegabitsPerSecond()
    {
        // Act
        var result = _parser.ParseResult(ResultLine, Started);

        // Assert
        Assert.Equal(new SpeedTestResult(Started, 500, 20, 12.25, "Example ISP"), result);
    }

    [Fact]
    public void GivenAFractionalBandwidth_WhenParsing_ThenItIsRoundedToTwoDecimals()
    {
        // Arrange
        const string Line = """{"type":"result","download":{"bandwidth":1234567},"upload":{"bandwidth":7654321}}""";

        // Act
        var result = _parser.ParseResult(Line, Started);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(9.88, result.DownloadMbps);
        Assert.Equal(61.23, result.UploadMbps);
        Assert.Null(result.PingMs);
        Assert.Null(result.Server);
    }

    [Fact]
    public void GivenLogLinesAndNoiseBeforeTheResult_WhenParsing_ThenTheResultIsFound()
    {
        // Arrange
        var output = string.Join(
            "\r\n",
            "Speedtest by Ookla",
            "{ not json",
            "[1,2,3]",
            """{"type":"log","level":"info","message":"hello"}""",
            """{"type":"result","download":{"bandwidth":"fast"},"upload":{"bandwidth":1}}""",
            ResultLine);

        // Act
        var result = _parser.ParseResult(output, Started);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(500, result.DownloadMbps);
    }

    [Theory]
    [MemberData(nameof(IncompleteResults))]
    public void GivenNoCompleteResult_WhenParsing_ThenThereIsNone(string output)
    {
        // Act
        var result = _parser.ParseResult(output, Started);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData("""{"id":5}""")]
    [InlineData("\"Example ISP\"")]
    public void GivenAResultWithAServerWithoutAName_WhenParsing_ThenTheServerIsNull(string server)
    {
        // Arrange
        var line = $$$"""{"type":"result","download":{"bandwidth":1},"upload":{"bandwidth":1},"server":{{{server}}},"ping":{"latency":"x"}}""";

        // Act
        var result = _parser.ParseResult(line, Started);

        // Assert
        Assert.NotNull(result);
        Assert.Null(result.Server);
        Assert.Null(result.PingMs);
    }

    [Fact]
    public void GivenAnErrorLogLine_WhenFindingTheError_ThenItsMessageIsReturned()
    {
        // Arrange
        var output = string.Join(
            "\n",
            """{"type":"log","level":"info","message":"starting"}""",
            """{"type":"log","level":"error","message":5}""",
            """{"type":"log","level":"error","message":"Configuration - Couldn't resolve host name"}""");

        // Act
        var error = _parser.FindError(output);

        // Assert
        Assert.Equal("Configuration - Couldn't resolve host name", error);
    }

    [Fact]
    public void GivenNoErrorLogLine_WhenFindingTheError_ThenThereIsNone()
    {
        // Act
        var error = _parser.FindError("plain text\n" + ResultLine);

        // Assert
        Assert.Null(error);
    }

    [Fact]
    public void GivenNoOutput_WhenParsing_ThenThrows()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => _parser.ParseResult(null!, Started));
        Assert.Throws<ArgumentNullException>(() => _parser.FindError(null!));
    }
}
