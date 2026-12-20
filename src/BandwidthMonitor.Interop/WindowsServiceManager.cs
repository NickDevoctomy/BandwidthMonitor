using System.Diagnostics.CodeAnalysis;
using System.ServiceProcess;
using BandwidthMonitor.Core.Native;

namespace BandwidthMonitor.Interop;

/// <summary>
/// <see cref="IServiceManager"/> over <see cref="ServiceController"/>. The installer lets interactive users start
/// and stop the service without elevation.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Thin service controller adapter; exercised by running the tray app.")]
public sealed class WindowsServiceManager : IServiceManager
{
    /// <summary>The Windows service's name.</summary>
    public const string ServiceName = "BandwidthMonitor";

    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(60);

    /// <inheritdoc />
    public ServiceState Query()
    {
        try
        {
            using var controller = new ServiceController(ServiceName);
            return controller.Status switch
            {
                ServiceControllerStatus.Running => ServiceState.Running,
                ServiceControllerStatus.StartPending or ServiceControllerStatus.ContinuePending => ServiceState.Starting,
                ServiceControllerStatus.StopPending or ServiceControllerStatus.PausePending => ServiceState.Stopping,
                _ => ServiceState.Stopped,
            };
        }
        catch (InvalidOperationException)
        {
            return ServiceState.NotInstalled;
        }
    }

    /// <inheritdoc />
    public Task StartAsync() => Task.Run(() => Change(start: true));

    /// <inheritdoc />
    public Task StopAsync() => Task.Run(() => Change(start: false));

    /// <summary>Starts or stops the service. Failures surface as <see cref="InvalidOperationException"/> (for example
    /// access denied) or <see cref="System.TimeoutException"/>.</summary>
    private static void Change(bool start)
    {
        using var controller = new ServiceController(ServiceName);
        try
        {
            if (start)
            {
                controller.Start();
            }
            else
            {
                controller.Stop();
            }

            controller.WaitForStatus(start ? ServiceControllerStatus.Running : ServiceControllerStatus.Stopped, WaitTimeout);
        }
        catch (System.ServiceProcess.TimeoutException ex)
        {
            throw new System.TimeoutException($"The service did not {(start ? "start" : "stop")} within {WaitTimeout.TotalSeconds:0} seconds.", ex);
        }
    }
}
