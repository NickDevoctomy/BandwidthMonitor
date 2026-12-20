using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Hosting;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.Core.UnitTests.Hosting;

public sealed class ClientServiceModuleTests
{
    [Fact]
    public void GivenTheNativeAdapters_WhenRegistering_ThenTheContainerIsValid()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Substitute.For<IControlTransport>());
        services.AddSingleton(Substitute.For<ITokenStore>());
        services.AddSingleton(Substitute.For<IHttpClientFactory>());
        services.AddSingleton<IAppPaths>(new AppPaths(@"C:\data"));

        // Act
        new ClientServiceModule().Register(services);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        // Assert
        Assert.IsType<ControlClient>(provider.GetRequiredService<IControlClient>());
        Assert.IsType<TokenSynchronizer>(provider.GetRequiredService<ITokenSynchronizer>());
        Assert.IsType<SettingsStore>(provider.GetRequiredService<ISettingsStore>());
        Assert.IsType<ApplicationStarter>(provider.GetRequiredService<IApplicationStarter>());
        Assert.IsType<HomeAssistantClient>(provider.GetRequiredService<IHomeAssistantClient>());
    }

    [Fact]
    public void GivenNoServiceCollection_WhenRegistering_ThenThrows()
    {
        // Arrange
        var module = new ClientServiceModule();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => module.Register(null!));
    }
}
