using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using BandwidthMonitor.Core.Native;

namespace BandwidthMonitor.Interop;

/// <summary>
/// <see cref="IShellLauncher"/> over the Windows shell.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Thin shell adapter; exercised by running the tray app.")]
public sealed class ShellLauncher : IShellLauncher
{
    /// <inheritdoc />
    public void Open(string path)
    {
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
