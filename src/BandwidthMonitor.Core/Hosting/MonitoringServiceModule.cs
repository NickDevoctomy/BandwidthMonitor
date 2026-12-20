using System.IO.Abstractions;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Core.SpeedTest;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BandwidthMonitor.Core.Hosting;

/// <summary>
/// Registers the Windows service's platform-neutral services: the schedule, the speed test, Home Assistant and
/// the control pipe server.
/// </summary>
/// <remarks>
/// The host must also register <see cref="IAppPaths"/>, the native adapters (<see cref="Native.IProcessRunner"/>,
/// <see cref="Native.ITokenStore"/>, <see cref="IControlListener"/>) and an <see cref="IHttpClientFactory"/>.
/// The real file system and clock are registered unless already present.
/// </remarks>
public sealed class MonitoringServiceModule : IServiceModule
{
    /// <inheritdoc />
    public void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IFileSystem, FileSystem>();
        services.TryAddSingleton<ControlJson>();
        services.AddSingleton<ISettingsStore, SettingsStore>();
        services.AddSingleton<ISettingsProvider, SettingsProvider>();
        services.AddSingleton<IResultStore, ResultStore>();
        services.AddSingleton<IMonitorState, MonitorState>();
        services.AddSingleton<ISpeedTestOutputParser, SpeedTestOutputParser>();
        services.AddSingleton<ISpeedTestRunner, SpeedTestRunner>();
        services.AddSingleton<IHomeAssistantClient, HomeAssistantClient>();
        services.AddSingleton<ITestCycle, TestCycle>();
        services.AddSingleton<IMonitorScheduler, MonitorScheduler>();
        services.AddSingleton<IControlRequestHandler, ControlRequestHandler>();
        services.AddHostedService<MonitorWorker>();
        services.AddHostedService<ControlServer>();
    }
}
