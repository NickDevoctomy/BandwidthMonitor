using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using BandwidthMonitor.Core.HomeAssistant;
using BandwidthMonitor.Core.Hosting;
using BandwidthMonitor.Core.Settings;
using BandwidthMonitor.Interop;
using Serilog;
using Serilog.Events;

namespace BandwidthMonitor.Service;

/// <summary>
/// The service's composition root.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Composition root; wiring is verified by the service registration tests.")]
internal static class Program
{
    private static void Main(string[] args)
    {
        var paths = new AppPaths(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BandwidthMonitor"));

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });

        var services = builder.Services;
        services.AddWindowsService(options => options.ServiceName = WindowsServiceManager.ServiceName);
        services.AddSerilog(logger => logger
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
            .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
            .WriteTo.File(
                Path.Combine(paths.LogDirectory, "service-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                shared: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}",
                formatProvider: CultureInfo.InvariantCulture));

        services.AddHttpClient(HomeAssistantClient.HttpClientName, client => client.Timeout = HomeAssistantClient.RequestTimeout);
        services.AddSingleton<IAppPaths>(paths);

        IServiceModule[] modules = [new MonitoringServiceModule(), new InteropServiceModule()];
        foreach (var module in modules)
        {
            module.Register(services);
        }

        builder.Build().Run();
    }
}
