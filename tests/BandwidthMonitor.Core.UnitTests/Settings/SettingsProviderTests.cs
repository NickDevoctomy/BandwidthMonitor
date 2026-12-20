using BandwidthMonitor.Core.Settings;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.Core.UnitTests.Settings;

public sealed class SettingsProviderTests
{
    private readonly ISettingsStore _store = Substitute.For<ISettingsStore>();

    [Fact]
    public void GivenStoredSettings_WhenCreated_ThenTheyAreCurrent()
    {
        // Arrange
        var stored = new MonitorSettings { IntervalMinutes = 10 };
        _store.Load().Returns(stored);

        // Act
        var provider = CreateProvider();

        // Assert
        Assert.Same(stored, provider.Current);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(InvalidDataException))]
    public void GivenUnreadableSettings_WhenCreated_ThenTheDefaultsAreCurrent(Type exceptionType)
    {
        // Arrange
        _store.Load().Returns(_ => throw (Exception)Activator.CreateInstance(exceptionType)!);

        // Act
        var provider = CreateProvider();

        // Assert
        Assert.Equal(new MonitorSettings(), provider.Current);
    }

    [Fact]
    public void GivenNewSettings_WhenSaving_ThenTheyAreStoredMadeCurrentAndAnnounced()
    {
        // Arrange
        _store.Load().Returns(new MonitorSettings());
        var provider = CreateProvider();
        var changed = 0;
        provider.Changed += (_, _) => changed++;
        var updated = new MonitorSettings { IntervalMinutes = 60 };

        // Act
        provider.Save(updated);

        // Assert
        _store.Received(1).Save(updated);
        Assert.Same(updated, provider.Current);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void GivenNoListeners_WhenSaving_ThenItStillSaves()
    {
        // Arrange
        _store.Load().Returns(new MonitorSettings());
        var provider = CreateProvider();

        // Act
        provider.Save(new MonitorSettings { IntervalMinutes = 60 });

        // Assert
        Assert.Equal(60, provider.Current.IntervalMinutes);
    }

    [Fact]
    public void GivenTheStoreFails_WhenSaving_ThenTheCurrentSettingsStay()
    {
        // Arrange
        var original = new MonitorSettings();
        _store.Load().Returns(original);
        _store.When(s => s.Save(Arg.Any<MonitorSettings>())).Do(_ => throw new IOException("disk full"));
        var provider = CreateProvider();

        // Act
        Assert.Throws<IOException>(() => provider.Save(new MonitorSettings { IntervalMinutes = 60 }));

        // Assert
        Assert.Same(original, provider.Current);
    }

    [Fact]
    public void GivenNoSettings_WhenSaving_ThenThrows()
    {
        // Arrange
        var provider = CreateProvider();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => provider.Save(null!));
    }

    private SettingsProvider CreateProvider() => new(_store, NullLogger<SettingsProvider>.Instance);
}
