namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// What the service reports to the tray app.
/// </summary>
public sealed class MonitorStatus
{
    /// <summary>Gets or sets when the service started; changes each time it restarts.</summary>
    public DateTimeOffset ServiceStartedAt { get; set; }

    /// <summary>Gets or sets a value indicating whether a test is running now.</summary>
    public bool TestRunning { get; set; }

    /// <summary>Gets or sets when the last successful test started.</summary>
    public DateTimeOffset? LastTestTime { get; set; }

    /// <summary>Gets or sets the last download speed, in Mbps.</summary>
    public double? DownloadMbps { get; set; }

    /// <summary>Gets or sets the last upload speed, in Mbps.</summary>
    public double? UploadMbps { get; set; }

    /// <summary>Gets or sets when the next scheduled test is due.</summary>
    public DateTimeOffset? NextTestTime { get; set; }

    /// <summary>Gets or sets why the most recent test failed; cleared by the next successful test.</summary>
    public string? LastError { get; set; }

    /// <summary>Gets or sets when the most recent test failed.</summary>
    public DateTimeOffset? LastErrorTime { get; set; }

    /// <summary>Gets or sets why the most recent Home Assistant update failed, or <see langword="null"/>.</summary>
    public string? HomeAssistantError { get; set; }

    /// <summary>Gets or sets a value indicating whether the service holds a Home Assistant token.</summary>
    public bool HasToken { get; set; }

    /// <summary>Gets or sets a value indicating whether the Home Assistant URL is set.</summary>
    public bool HasHomeAssistantUrl { get; set; }

    /// <summary>Gets or sets a value indicating whether the caller may change settings and the token.</summary>
    public bool CanEditSettings { get; set; }
}
