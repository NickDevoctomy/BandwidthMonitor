using System.Diagnostics.CodeAnalysis;
using System.Windows;
using BandwidthMonitor.ViewModels;

namespace BandwidthMonitor.Views;

/// <summary>
/// The Settings dialog. Its behaviour is in <see cref="SettingsViewModel"/>.
/// </summary>
/// <remarks>
/// <see cref="System.Windows.Controls.PasswordBox.Password"/> can't be bound, by WPF's design, so the token is passed to
/// the view model from its change event, and the box is cleared when the view model has saved it.
/// </remarks>
[ExcludeFromCodeCoverage(Justification = "WPF view; behaviour is in SettingsViewModel.")]
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsWindow"/> class.
    /// </summary>
    /// <param name="viewModel">The dialog's view model.</param>
    public SettingsWindow(SettingsViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.CloseRequested += (_, _) => Close();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsViewModel.NewToken) && viewModel.NewToken.Length == 0)
            {
                TokenBox.Clear();
            }
        };
        Loaded += async (_, _) => await viewModel.LoadAsync().ConfigureAwait(true);
    }

    private void OnTokenChanged(object sender, RoutedEventArgs e) => _viewModel.NewToken = TokenBox.Password;
}
