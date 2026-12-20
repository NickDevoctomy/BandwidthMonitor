using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.UnitTests.Settings;

public sealed class MonitorSettingsTests
{
    private static readonly MonitorSettings Valid = new() { HomeAssistantUrl = "http://ha.local:8123", DownloadEntityId = "input_number.download", UploadEntityId = "input_number.upload" };

    public static TheoryData<MonitorSettings, string?> Cases => new()
    {
        { new MonitorSettings(), null },
        { Valid, null },
        { Valid with { HomeAssistantUrl = "https://ha.example.com" }, null },
        { Valid with { IntervalMinutes = 0 }, "The test interval must be between 1 and 1440 minutes." },
        { Valid with { IntervalMinutes = 1441 }, "The test interval must be between 1 and 1440 minutes." },
        { Valid with { SpeedtestTimeoutSeconds = 29 }, "The speed test timeout must be between 30 and 900 seconds." },
        { Valid with { SpeedtestTimeoutSeconds = 901 }, "The speed test timeout must be between 30 and 900 seconds." },
        { Valid with { SpeedtestPath = " " }, "The speedtest program is required." },
        { Valid with { HomeAssistantUrl = "ha.local" }, "The Home Assistant URL must start with http:// or https://." },
        { Valid with { HomeAssistantUrl = "ftp://ha.local" }, "The Home Assistant URL must start with http:// or https://." },
        { Valid with { DownloadEntityId = string.Empty }, "The download and upload entities are required when Home Assistant is set." },
        { Valid with { UploadEntityId = " " }, "The download and upload entities are required when Home Assistant is set." },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void GivenSettings_WhenValidating_ThenTheProblemIsReported(MonitorSettings settings, string? expected)
    {
        // Act
        var error = settings.Validate();

        // Assert
        Assert.Equal(expected, error);
    }

    [Fact]
    public void GivenUntidySettings_WhenNormalizing_ThenWhitespaceAndTheTrailingSlashGo()
    {
        // Arrange
        var settings = new MonitorSettings
        {
            SpeedtestPath = @" C:\Tools\speedtest.exe ",
            HomeAssistantUrl = " http://ha.local:8123/ ",
            DownloadEntityId = " input_number.down ",
            UploadEntityId = " input_number.up ",
        };

        // Act
        var normalized = settings.Normalize();

        // Assert
        Assert.Equal(@"C:\Tools\speedtest.exe", normalized.SpeedtestPath);
        Assert.Equal("http://ha.local:8123", normalized.HomeAssistantUrl);
        Assert.Equal("input_number.down", normalized.DownloadEntityId);
        Assert.Equal("input_number.up", normalized.UploadEntityId);
    }

    [Fact]
    public void GivenTheDefaults_WhenReading_ThenTheyMatchThePowerShellVersion()
    {
        // Act
        var settings = new MonitorSettings();

        // Assert
        Assert.Equal(30, settings.IntervalMinutes);
        Assert.True(settings.RunOnStart);
        Assert.Equal("speedtest", settings.SpeedtestPath);
        Assert.True(settings.AcceptSpeedtestLicense);
        Assert.Equal(180, settings.SpeedtestTimeoutSeconds);
        Assert.Equal(string.Empty, settings.HomeAssistantUrl);
        Assert.Equal(string.Empty, settings.DownloadEntityId);
        Assert.Equal(string.Empty, settings.UploadEntityId);
    }
}
