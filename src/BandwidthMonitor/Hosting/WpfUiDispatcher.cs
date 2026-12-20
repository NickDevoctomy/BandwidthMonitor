using System.Diagnostics.CodeAnalysis;
using System.Windows.Threading;
using BandwidthMonitor.Core.Threading;

namespace BandwidthMonitor.Hosting;

/// <summary>
/// <see cref="IUiDispatcher"/> over a WPF <see cref="Dispatcher"/>.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Thin WPF adapter; needs a running dispatcher.")]
public sealed class WpfUiDispatcher : IUiDispatcher
{
    private readonly Dispatcher _dispatcher;

    /// <summary>
    /// Initializes a new instance of the <see cref="WpfUiDispatcher"/> class.
    /// </summary>
    /// <param name="dispatcher">The UI thread's dispatcher.</param>
    public WpfUiDispatcher(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    /// <inheritdoc />
    public void Post(Action action) => _dispatcher.BeginInvoke(action);
}
