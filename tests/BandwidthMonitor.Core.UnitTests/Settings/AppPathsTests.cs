using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.UnitTests.Settings;

public sealed class AppPathsTests
{
    [Fact]
    public void GivenADataFolder_WhenReadingPaths_ThenTheyAreInsideIt()
    {
        // Arrange
        var paths = new AppPaths(@"C:\ProgramData\BandwidthMonitor");

        // Act & Assert
        Assert.Equal(@"C:\ProgramData\BandwidthMonitor", paths.DataDirectory);
        Assert.Equal(Path.Combine(@"C:\ProgramData\BandwidthMonitor", "settings.json"), paths.SettingsFile);
        Assert.Equal(Path.Combine(@"C:\ProgramData\BandwidthMonitor", "state.json"), paths.StateFile);
        Assert.Equal(Path.Combine(@"C:\ProgramData\BandwidthMonitor", "Logs"), paths.LogDirectory);
    }

    [Fact]
    public void GivenNoDataFolder_WhenCreating_ThenThrows()
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() => new AppPaths(string.Empty));
    }
}
