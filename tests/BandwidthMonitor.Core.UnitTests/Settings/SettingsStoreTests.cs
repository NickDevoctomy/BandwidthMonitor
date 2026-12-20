using System.IO.Abstractions.TestingHelpers;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.UnitTests.Settings;

public sealed class SettingsStoreTests
{
    private readonly MockFileSystem _fileSystem = new();
    private readonly AppPaths _paths = new(@"C:\data");

    [Fact]
    public void GivenNoFile_WhenLoading_ThenTheDefaultsAreReturned()
    {
        // Arrange
        var store = CreateStore();

        // Act
        var settings = store.Load();

        // Assert
        Assert.Equal(new MonitorSettings(), settings);
    }

    [Fact]
    public void GivenSavedSettings_WhenLoading_ThenTheyComeBack()
    {
        // Arrange
        var store = CreateStore();
        var saved = new MonitorSettings { IntervalMinutes = 15, HomeAssistantUrl = "http://ha.local:8123" };
        store.Save(saved);

        // Act
        var loaded = store.Load();

        // Assert
        Assert.Equal(saved, loaded);
    }

    [Fact]
    public void GivenAFileWithSomeValues_WhenLoading_ThenTheRestAreDefaults()
    {
        // Arrange
        _fileSystem.AddFile(_paths.SettingsFile, new MockFileData("""{ "intervalMinutes": 5 }"""));
        var store = CreateStore();

        // Act
        var settings = store.Load();

        // Assert
        Assert.Equal(new MonitorSettings { IntervalMinutes = 5 }, settings);
    }

    [Fact]
    public void GivenAFileHoldingNull_WhenLoading_ThenTheDefaultsAreReturned()
    {
        // Arrange
        _fileSystem.AddFile(_paths.SettingsFile, new MockFileData("null"));
        var store = CreateStore();

        // Act
        var settings = store.Load();

        // Assert
        Assert.Equal(new MonitorSettings(), settings);
    }

    [Fact]
    public void GivenInvalidJson_WhenLoading_ThenInvalidDataIsReported()
    {
        // Arrange
        _fileSystem.AddFile(_paths.SettingsFile, new MockFileData("{ not json"));
        var store = CreateStore();

        // Act & Assert
        var exception = Assert.Throws<InvalidDataException>(store.Load);
        Assert.Contains(_paths.SettingsFile, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenNoDataFolder_WhenSaving_ThenItIsCreated()
    {
        // Arrange
        var store = CreateStore();

        // Act
        store.Save(new MonitorSettings());

        // Assert
        Assert.True(_fileSystem.File.Exists(_paths.SettingsFile));
    }

    private SettingsStore CreateStore() => new(_fileSystem, _paths);
}
