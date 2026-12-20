namespace BandwidthMonitor.Core.Control;

/// <summary>
/// The commands the tray app sends over the control pipe. Sent as their names.
/// </summary>
public enum ControlCommand
{
    /// <summary>Returns the status.</summary>
    Status,

    /// <summary>Starts a test now.</summary>
    RunNow,

    /// <summary>Returns the settings.</summary>
    GetSettings,

    /// <summary>Saves new settings. Administrators only.</summary>
    SaveSettings,

    /// <summary>Stores or clears the service's copy of the Home Assistant token. Administrators only.</summary>
    SetToken,
}
