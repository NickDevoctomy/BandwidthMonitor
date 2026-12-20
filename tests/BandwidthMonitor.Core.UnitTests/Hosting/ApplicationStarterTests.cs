using BandwidthMonitor.Core.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.Core.UnitTests.Hosting;

public sealed class ApplicationStarterTests
{
    [Fact]
    public void GivenStartables_WhenStartingAll_ThenEachIsStartedInOrder()
    {
        // Arrange
        var order = new List<string>();
        var first = Substitute.For<IStartable>();
        first.When(s => s.Start()).Do(_ => order.Add("first"));
        var second = Substitute.For<IStartable>();
        second.When(s => s.Start()).Do(_ => order.Add("second"));
        var starter = new ApplicationStarter([first, second], NullLogger<ApplicationStarter>.Instance);

        // Act
        starter.StartAll();

        // Assert
        Assert.Equal(["first", "second"], order);
    }
}
