namespace BandwidthMonitor.Core.Native;

/// <summary>
/// Opens files and folders with their default program.
/// </summary>
public interface IShellLauncher
{
    /// <summary>Opens a file or folder.</summary>
    /// <param name="path">The full path.</param>
    void Open(string path);
}
