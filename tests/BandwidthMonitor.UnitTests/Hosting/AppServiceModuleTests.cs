using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Hosting;
using BandwidthMonitor.Core.Native;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Core.Threading;
using BandwidthMonitor.Hosting;
using BandwidthMonitor.UnitTests.TestDoubles;
using BandwidthMonitor.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BandwidthMonitor.UnitTests.Hosting;

public sealed class AppServiceModuleTests
{
    [Fact]
    public void GivenCoreAndNativeFakes_WhenRegistering_ThenTheContainerIsValid()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Substitute.For<IControlTransport>());
        services.AddSingleton(Substitute.For<ITokenStore>());
        services.AddSingleton(Substitute.For<System.Net.Http.IHttpClientFactory>());
        services.AddSingleton(Substitute.For<IServiceManager>());
        services.AddSingleton(Substitute.For<IShellLauncher>());
        services.AddSingleton(Substitute.For<IAppLifetime>());
        services.AddSingleton<IUiDispatcher>(new InlineDispatcher());
        services.AddSingleton<IAppPaths>(new AppPaths(@"C:\data"));
        new ClientServiceModule().Register(services);

        // Act
        new AppServiceModule().Register(services);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        // Assert
        Assert.Same(provider.GetRequiredService<TrayViewModel>(), provider.GetServices<IStartable>().Single());
        Assert.NotNull(provider.GetRequiredService<SettingsViewModel>());
        Assert.NotNull(provider.GetRequiredService<IDialogService>());
    }

    [Fact]
    public void GivenNoServiceCollection_WhenRegistering_ThenThrows()
    {
        // Arrange
        var module = new AppServiceModule();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => module.Register(null!));
    }
}
