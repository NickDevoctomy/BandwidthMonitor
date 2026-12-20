using BandwidthMonitor.Core.Monitoring;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// One JSON line back from the service.
/// </summary>
public sealed class PipeResponse
{
    /// <summary>Gets or sets a value indicating whether the command succeeded.</summary>
    public bool Ok { get; set; }

    /// <summary>Gets or sets why the command failed.</summary>
    public string? Error { get; set; }

    /// <summary>Gets or sets the status after the command.</summary>
    public MonitorStatus? Status { get; set; }

    /// <summary>Gets or sets the settings, for <see cref="ControlCommand.GetSettings"/> and <see cref="ControlCommand.SaveSettings"/>.</summary>
    public MonitorSettings? Settings { get; set; }

    /// <summary>Creates a failed response.</summary>
    /// <param name="error">Why the command failed.</param>
    /// <returns>The response.</returns>
    public static PipeResponse Fail(string error) => new() { Ok = false, Error = error };
}
