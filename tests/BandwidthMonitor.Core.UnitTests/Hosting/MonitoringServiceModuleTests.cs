using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Hosting;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.Core.UnitTests.Hosting;

public sealed class MonitoringServiceModuleTests
{
    [Fact]
    public void GivenTheNativeAdapters_WhenRegistering_ThenTheContainerIsValidAndHostsBothWorkers()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Substitute.For<IProcessRunner>());
        services.AddSingleton(Substitute.For<ITokenStore>());
        services.AddSingleton(Substitute.For<IControlListener>());
        services.AddSingleton(Substitute.For<IHttpClientFactory>());
        services.AddSingleton<IAppPaths>(new AppPaths(@"C:\data"));

        // Act
        new MonitoringServiceModule().Register(services);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        // Assert
        Assert.Equal(
            [typeof(MonitorWorker), typeof(ControlServer)],
            provider.GetServices<IHostedService>().Select(s => s.GetType()));
        Assert.NotNull(provider.GetRequiredService<IControlRequestHandler>());
    }

    [Fact]
    public void GivenNoServiceCollection_WhenRegistering_ThenThrows()
    {
        // Arrange
        var module = new MonitoringServiceModule();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => module.Register(null!));
    }
}
