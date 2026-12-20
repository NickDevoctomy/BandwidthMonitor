using System.Diagnostics.CodeAnalysis;
using System.Windows;

namespace BandwidthMonitor.Hosting;

/// <summary>
/// <see cref="IAppLifetime"/> over a WPF <see cref="Application"/>.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Thin WPF adapter; needs a running application.")]
public sealed class WpfAppLifetime : IAppLifetime
{
    private readonly Application _application;

    /// <summary>
    /// Initializes a new instance of the <see cref="WpfAppLifetime"/> class.
    /// </summary>
    /// <param name="application">The running application.</param>
    public WpfAppLifetime(Application application)
    {
        _application = application;
    }

    /// <inheritdoc />
    public void Shutdown() => _application.Shutdown();
}
