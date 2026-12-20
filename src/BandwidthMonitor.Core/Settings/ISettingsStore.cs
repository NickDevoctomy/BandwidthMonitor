namespace BandwidthMonitor.Core.Settings;

/// <summary>
/// Reads and writes <see cref="IAppPaths.SettingsFile"/>.
/// </summary>
public interface ISettingsStore
{
    /// <summary>Reads the settings.</summary>
    /// <returns>The stored settings, or the defaults when there is no file.</returns>
    /// <exception cref="InvalidDataException">The file is not valid settings JSON.</exception>
    MonitorSettings Load();

    /// <summary>Writes the settings.</summary>
    /// <param name="settings">The settings to write.</param>
    void Save(MonitorSettings settings);
}
