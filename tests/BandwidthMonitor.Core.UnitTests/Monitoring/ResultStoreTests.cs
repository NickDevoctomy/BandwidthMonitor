using System.IO.Abstractions.TestingHelpers;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.UnitTests.Monitoring;

public sealed class ResultStoreTests
{
    private readonly MockFileSystem _fileSystem = new();
    private readonly AppPaths _paths = new(@"C:\data");

    [Fact]
    public void GivenNoFile_WhenLoading_ThenThereIsNoResult()
    {
        // Act
        var result = CreateStore().Load();

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void GivenASavedResult_WhenLoading_ThenItComesBack()
    {
        // Arrange
        var store = CreateStore();
        var saved = new SavedResult(new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.Zero), 500, 20);
        store.Save(saved);

        // Act
        var loaded = store.Load();

        // Assert
        Assert.Equal(saved, loaded);
    }

    [Fact]
    public void GivenInvalidJson_WhenLoading_ThenThereIsNoResult()
    {
        // Arrange
        _fileSystem.AddFile(_paths.StateFile, new MockFileData("{ broken"));

        // Act
        var result = CreateStore().Load();

        // Assert
        Assert.Null(result);
    }

    private ResultStore CreateStore() => new(_fileSystem, _paths);
}
