using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows;
using BandwidthMonitor.Views;
using Microsoft.Win32;

namespace BandwidthMonitor.Hosting;

/// <summary>
/// <see cref="IDialogService"/> that shows one modeless Settings window at a time.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Creates and shows WPF windows; the dialog's behaviour is in its view model.")]
public sealed class WpfDialogService : IDialogService
{
    private readonly Func<SettingsWindow> _createSettings;
    private SettingsWindow? _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="WpfDialogService"/> class.
    /// </summary>
    /// <param name="createSettings">Creates a Settings window.</param>
    public WpfDialogService(Func<SettingsWindow> createSettings)
    {
        _createSettings = createSettings;
    }

    /// <inheritdoc />
    public void ShowSettings()
    {
        if (_settings is not null)
        {
            if (_settings.WindowState == WindowState.Minimized)
            {
                _settings.WindowState = WindowState.Normal;
            }

            _settings.Activate();
            return;
        }

        _settings = _createSettings();
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        _settings.Activate();
    }

    /// <inheritdoc />
    public string? PickProgram(string currentPath)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose the Ookla speedtest program",
            Filter = "Programs (*.exe)|*.exe",
            CheckFileExists = true,
        };
        if (Path.IsPathFullyQualified(currentPath))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(currentPath);
            dialog.FileName = Path.GetFileName(currentPath);
        }

        return dialog.ShowDialog(_settings) == true ? dialog.FileName : null;
    }
}
