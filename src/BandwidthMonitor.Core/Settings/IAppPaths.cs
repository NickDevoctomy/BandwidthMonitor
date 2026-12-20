namespace BandwidthMonitor.Core.Settings;

/// <summary>
/// Where the service keeps its settings, last result and logs.
/// </summary>
public interface IAppPaths
{
    /// <summary>Gets the data folder, <c>%ProgramData%\BandwidthMonitor</c>.</summary>
    string DataDirectory { get; }

    /// <summary>Gets the settings file. It holds no secrets.</summary>
    string SettingsFile { get; }

    /// <summary>Gets the file holding the last successful result.</summary>
    string StateFile { get; }

    /// <summary>Gets the service's log folder.</summary>
    string LogDirectory { get; }
}
