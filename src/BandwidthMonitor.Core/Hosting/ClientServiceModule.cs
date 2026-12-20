using System.IO.Abstractions;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BandwidthMonitor.Core.Hosting;

/// <summary>
/// Registers the tray app's platform-neutral services: the control pipe client, token synchronisation and the Home
/// Assistant client for the Settings window's test.
/// </summary>
/// <remarks>
/// The host must also register <see cref="IAppPaths"/> and the native adapters (<see cref="IControlTransport"/>,
/// <see cref="Native.ITokenStore"/>, <see cref="Native.IServiceManager"/>, <see cref="Native.IShellLauncher"/>) and an
/// <see cref="IHttpClientFactory"/>.
/// The real file system and clock are registered unless already present.
/// </remarks>
public sealed class ClientServiceModule : IServiceModule
{
    /// <inheritdoc />
    public void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IFileSystem, FileSystem>();
        services.TryAddSingleton<ControlJson>();
        services.AddSingleton<ISettingsStore, SettingsStore>();
        services.AddSingleton<IControlClient, ControlClient>();
        services.AddSingleton<ITokenSynchronizer, TokenSynchronizer>();
        services.AddSingleton<IHomeAssistantClient, HomeAssistantClient>();
        services.AddSingleton<IApplicationStarter, ApplicationStarter>();
    }
}
