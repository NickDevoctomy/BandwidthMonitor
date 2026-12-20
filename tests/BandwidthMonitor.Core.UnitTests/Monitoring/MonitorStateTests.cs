using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.SpeedTest;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace BandwidthMonitor.Core.UnitTests.Monitoring;

public sealed class MonitorStateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero);

    private readonly IResultStore _store = Substitute.For<IResultStore>();
    private readonly FakeTimeProvider _time = new(Now);

    [Fact]
    public void GivenASavedResult_WhenCreated_ThenItIsTheLastResult()
    {
        // Arrange
        _store.Load().Returns(new SavedResult(Now.AddHours(-1), 500, 20));

        // Act
        var status = CreateState().Snapshot();

        // Assert
        Assert.Equal(Now.AddHours(-1), status.LastTestTime);
        Assert.Equal(500, status.DownloadMbps);
        Assert.Equal(20, status.UploadMbps);
        Assert.Equal(Now, status.ServiceStartedAt);
    }

    [Fact]
    public void GivenNoSavedResult_WhenCreated_ThenThereIsNoLastResult()
    {
        // Arrange
        _store.Load().Returns((SavedResult?)null);

        // Act
        var status = CreateState().Snapshot();

        // Assert
        Assert.Null(status.LastTestTime);
        Assert.Null(status.DownloadMbps);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void GivenTheSavedResultCannotBeRead_WhenCreated_ThenThereIsNoLastResult(Type exceptionType)
    {
        // Arrange
        _store.Load().Returns(_ => throw (Exception)Activator.CreateInstance(exceptionType)!);

        // Act
        var status = CreateState().Snapshot();

        // Assert
        Assert.Null(status.LastTestTime);
    }

    [Fact]
    public void GivenAFailure_WhenATestSucceeds_ThenTheResultIsRecordedSavedAndTheFailureCleared()
    {
        // Arrange
        var state = CreateState();
        state.RecordFailure("broken");
        var result = new SpeedTestResult(Now, 400, 40, 10, "server");

        // Act
        state.RecordSuccess(result);

        // Assert
        var status = state.Snapshot();
        Assert.Equal(400, status.DownloadMbps);
        Assert.Equal(40, status.UploadMbps);
        Assert.Equal(Now, status.LastTestTime);
        Assert.Null(status.LastError);
        Assert.Null(status.LastErrorTime);
        _store.Received(1).Save(new SavedResult(Now, 400, 40));
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void GivenTheResultCannotBeSaved_WhenATestSucceeds_ThenItIsStillRecorded(Type exceptionType)
    {
        // Arrange
        _store.When(s => s.Save(Arg.Any<SavedResult>())).Do(_ => throw (Exception)Activator.CreateInstance(exceptionType)!);
        var state = CreateState();

        // Act
        state.RecordSuccess(new SpeedTestResult(Now, 400, 40, null, null));

        // Assert
        Assert.Equal(400, state.Snapshot().DownloadMbps);
    }

    [Fact]
    public void GivenAState_WhenRecordingProgress_ThenTheSnapshotShowsIt()
    {
        // Arrange
        var state = CreateState();
        _time.Advance(TimeSpan.FromMinutes(5));

        // Act
        state.TestRunning = true;
        state.SetNextTest(Now.AddMinutes(30));
        state.RecordFailure("timed out");
        state.SetHomeAssistantError("401");

        // Assert
        var status = state.Snapshot();
        Assert.True(state.TestRunning);
        Assert.True(status.TestRunning);
        Assert.Equal(Now.AddMinutes(30), status.NextTestTime);
        Assert.Equal("timed out", status.LastError);
        Assert.Equal(Now.AddMinutes(5), status.LastErrorTime);
        Assert.Equal("401", status.HomeAssistantError);
    }

    [Fact]
    public void GivenNoResult_WhenRecordingSuccess_ThenThrows()
    {
        // Arrange
        var state = CreateState();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => state.RecordSuccess(null!));
    }

    private MonitorState CreateState() => new(_store, _time, NullLogger<MonitorState>.Instance);
}
