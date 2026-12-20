using BandwidthMonitor.Core.Hosting;
using BandwidthMonitor.ViewModels;
using BandwidthMonitor.Views;
using Microsoft.Extensions.DependencyInjection;

namespace BandwidthMonitor.Hosting;

/// <summary>
/// Registers the tray app's view models, views and presentation services.
/// </summary>
public sealed class AppServiceModule : IServiceModule
{
    /// <inheritdoc />
    public void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<TrayViewModel>();
        services.AddSingleton<IStartable>(sp => sp.GetRequiredService<TrayViewModel>());
        services.AddSingleton<IDialogService, WpfDialogService>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<SettingsWindow>();
        services.AddSingleton<Func<SettingsWindow>>(sp => () => sp.GetRequiredService<SettingsWindow>());
        services.AddSingleton<TrayIconHost>();
    }
}
