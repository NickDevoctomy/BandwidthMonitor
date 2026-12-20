using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// One JSON line from the tray app to the service.
/// </summary>
public sealed class PipeRequest
{
    /// <summary>Gets or sets the command, a <see cref="ControlCommand"/>.</summary>
    public ControlCommand Command { get; set; }

    /// <summary>Gets or sets the settings to save, for <see cref="ControlCommand.SaveSettings"/>.</summary>
    public MonitorSettings? Settings { get; set; }

    /// <summary>Gets or sets the token for <see cref="ControlCommand.SetToken"/>; empty clears it.</summary>
    public string? Token { get; set; }
}
