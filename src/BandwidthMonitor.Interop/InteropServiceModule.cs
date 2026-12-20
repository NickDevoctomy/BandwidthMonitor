using System.Diagnostics.CodeAnalysis;
using BandwidthMonitor.Core.Control;
using BandwidthMonitor.Core.Hosting;
using BandwidthMonitor.Core.Native;
using Microsoft.Extensions.DependencyInjection;

namespace BandwidthMonitor.Interop;

/// <summary>
/// Registers the Windows implementations of the Core native and control interfaces, for both the service and the
/// tray app.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Registration only; resolution is verified by the composition tests.")]
public sealed class InteropServiceModule : IServiceModule
{
    /// <inheritdoc />
    public void Register(IServiceCollection services)
    {
        services.AddSingleton<ITokenStore, CredentialManagerTokenStore>();
        services.AddSingleton<IProcessRunner, SystemProcessRunner>();
        services.AddSingleton<IControlListener, NamedPipeControlListener>();
        services.AddSingleton<IControlTransport, NamedPipeControlTransport>();
        services.AddSingleton<IServiceManager, WindowsServiceManager>();
        services.AddSingleton<IShellLauncher, ShellLauncher>();
    }
}
