using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Hosting;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Core.Threading;
using BandwidthMonitor.Hosting;
using BandwidthMonitor.Interop;
using BandwidthMonitor.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace BandwidthMonitor;

/// <summary>
/// The tray app's composition root: builds the container, starts polling and shows the icon.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Composition root; wiring is verified by the service registration tests.")]
[SuppressMessage("Reliability", "CA1001:Types that own disposable fields should be disposable", Justification = "WPF Application has no Dispose; the fields are disposed in OnExit.")]
public partial class App : Application
{
    private const string SingleInstanceName = @"Local\BandwidthMonitor.Tray";

    private SingleInstanceGuard? _instanceGuard;
    private IHost? _host;

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceGuard = new SingleInstanceGuard(SingleInstanceName);
        if (!_instanceGuard.TryAcquire())
        {
            Shutdown();
            return;
        }

        _host = BuildHost();
        var services = _host.Services;
        var logger = services.GetRequiredService<ILogger<App>>();
        DispatcherUnhandledException += (_, args) => OnUnhandledException(logger, args);

        services.GetRequiredService<IApplicationStarter>().StartAll();
        services.GetRequiredService<TrayIconHost>().Initialize();
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        _instanceGuard?.Dispose();
        base.OnExit(e);
    }

    private static void OnUnhandledException(Microsoft.Extensions.Logging.ILogger logger, DispatcherUnhandledExceptionEventArgs args)
    {
#pragma warning disable CA1848 // One-off crash logging; not on a hot path.
        logger.LogError(args.Exception, "Unhandled UI exception; continuing");
#pragma warning restore CA1848
        args.Handled = true;
    }

    private IHost BuildHost()
    {
        var serviceData = new AppPaths(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BandwidthMonitor"));
        var trayLogs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BandwidthMonitor", "Logs");

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = AppContext.BaseDirectory });
        var services = builder.Services;
        services.AddSerilog(logger => logger
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(trayLogs, "tray-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                formatProvider: CultureInfo.InvariantCulture));

        services.AddHttpClient(HomeAssistantClient.HttpClientName, client => client.Timeout = HomeAssistantClient.RequestTimeout);
        services.AddSingleton<IAppPaths>(serviceData);
        services.AddSingleton<IUiDispatcher>(new WpfUiDispatcher(Dispatcher));
        services.AddSingleton<IAppLifetime>(new WpfAppLifetime(this));

        IServiceModule[] modules = [new ClientServiceModule(), new InteropServiceModule(), new AppServiceModule()];
        foreach (var module in modules)
        {
            module.Register(services);
        }

        return builder.Build();
    }
}
