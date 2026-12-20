using BandwidthMonitor.Core.Hosting;

namespace BandwidthMonitor.Core.UnitTests.Hosting;

public sealed class SingleInstanceGuardTests
{
    private readonly string _name = $@"Local\BandwidthMonitor.Tests.{Guid.NewGuid():N}";

    [Fact]
    public void GivenNoOtherInstance_WhenAcquiring_ThenItSucceeds()
    {
        // Arrange
        using var guard = new SingleInstanceGuard(_name);

        // Act
        var acquired = guard.TryAcquire();

        // Assert
        Assert.True(acquired);
    }

    [Fact]
    public void GivenAnAcquiredGuard_WhenAcquiringAgain_ThenItStillSucceeds()
    {
        // Arrange
        using var guard = new SingleInstanceGuard(_name);
        guard.TryAcquire();

        // Act
        var acquired = guard.TryAcquire();

        // Assert
        Assert.True(acquired);
    }

    [Fact]
    public void GivenAnotherInstanceHoldsTheName_WhenAcquiring_ThenItFails()
    {
        // Arrange
        using var first = new SingleInstanceGuard(_name);
        first.TryAcquire();
        var acquired = true;

        // Act: a mutex is re-entrant on its owning thread, so the second instance must try from another thread.
        var thread = new Thread(() =>
        {
            using var second = new SingleInstanceGuard(_name);
            acquired = second.TryAcquire();
        });
        thread.Start();
        thread.Join();

        // Assert
        Assert.False(acquired);
    }

    [Fact]
    public void GivenADisposedGuard_WhenAnotherAcquires_ThenItSucceeds()
    {
        // Arrange
        var first = new SingleInstanceGuard(_name);
        first.TryAcquire();
        first.Dispose();
        using var second = new SingleInstanceGuard(_name);

        // Act
        var acquired = second.TryAcquire();

        // Assert
        Assert.True(acquired);
    }

    [Fact]
    public void GivenAGuardThatNeverAcquired_WhenDisposed_ThenNothingHappens()
    {
        // Arrange
        var guard = new SingleInstanceGuard(_name);

        // Act
        var exception = Record.Exception(guard.Dispose);

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public void GivenNoName_WhenCreating_ThenThrows()
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() => new SingleInstanceGuard(" "));
    }
}
