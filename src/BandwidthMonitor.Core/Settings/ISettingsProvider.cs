namespace BandwidthMonitor.Core.Settings;

/// <summary>
/// The service's current settings: loaded once at start, replaced when the tray app saves.
/// </summary>
public interface ISettingsProvider
{
    /// <summary>Raised after new settings are saved.</summary>
    event EventHandler? Changed;

    /// <summary>Gets the current settings.</summary>
    MonitorSettings Current { get; }

    /// <summary>Saves new settings and makes them current.</summary>
    /// <param name="settings">The new settings.</param>
    void Save(MonitorSettings settings);
}
