using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using BandwidthMonitor.ViewModels;
using H.NotifyIcon;
using H.NotifyIcon.Core;

namespace BandwidthMonitor.Views;

/// <summary>
/// The notification-area icon: the information icon normally, the warning icon while the service is not running or
/// the last test failed. Errors from <see cref="TrayViewModel.ErrorRaised"/> are shown as notifications.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "WPF/shell view; behaviour is in TrayViewModel.")]
public sealed class TrayIconHost : IDisposable
{
    private readonly TrayViewModel _viewModel;
    private TaskbarIcon? _icon;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrayIconHost"/> class.
    /// </summary>
    /// <param name="viewModel">The icon's and menu's view model.</param>
    public TrayIconHost(TrayViewModel viewModel)
    {
        _viewModel = viewModel;
    }

    /// <summary>Creates the icon.</summary>
    public void Initialize()
    {
        // The view model goes on the icon, not the menu: TaskbarIcon replaces its ContextMenu's DataContext with its
        // own. DataContext must be set before ContextMenu for the menu to pick it up.
        _icon = new TaskbarIcon
        {
            DataContext = _viewModel,
            ContextMenu = (ContextMenu)Application.Current.FindResource("TrayMenu"),
            ToolTipText = _viewModel.ToolTipText,
            Icon = CurrentIcon(),
            MenuActivation = PopupActivationMode.RightClick,
            DoubleClickCommand = _viewModel.OpenSettingsCommand,
        };
        _icon.ForceCreate(enablesEfficiencyMode: false);

        _viewModel.PropertyChanged += OnViewModelChanged;
        _viewModel.ErrorRaised += OnError;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _viewModel.PropertyChanged -= OnViewModelChanged;
        _viewModel.ErrorRaised -= OnError;
        _icon?.Dispose();
    }

    private Icon CurrentIcon() => _viewModel.IsWarning ? SystemIcons.Warning : SystemIcons.Information;

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_icon is null)
        {
            return;
        }

        if (e.PropertyName == nameof(TrayViewModel.ToolTipText))
        {
            _icon.ToolTipText = _viewModel.ToolTipText;
        }
        else if (e.PropertyName == nameof(TrayViewModel.IsWarning))
        {
            _icon.Icon = CurrentIcon();
        }
    }

    private void OnError(object? sender, TrayErrorEventArgs e) => _icon?.ShowNotification(e.Title, e.Message, NotificationIcon.Error);
}
