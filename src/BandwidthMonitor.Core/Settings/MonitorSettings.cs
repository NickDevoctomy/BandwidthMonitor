using System.Globalization;

namespace BandwidthMonitor.Core.Settings;

/// <summary>
/// The service's settings, stored in <see cref="IAppPaths.SettingsFile"/>. The Home Assistant token is not here:
/// it is in Credential Manager (<see cref="Native.ITokenStore"/>).
/// </summary>
public sealed record MonitorSettings
{
    /// <summary>The shortest allowed test interval, in minutes.</summary>
    public const int MinIntervalMinutes = 1;

    /// <summary>The longest allowed test interval, in minutes.</summary>
    public const int MaxIntervalMinutes = 1440;

    /// <summary>The shortest allowed speed test timeout, in seconds.</summary>
    public const int MinTimeoutSeconds = 30;

    /// <summary>The longest allowed speed test timeout, in seconds.</summary>
    public const int MaxTimeoutSeconds = 900;

    /// <summary>Gets the time between tests, in minutes.</summary>
    public int IntervalMinutes { get; init; } = 30;

    /// <summary>Gets a value indicating whether a test runs as soon as the service starts.</summary>
    public bool RunOnStart { get; init; } = true;

    /// <summary>Gets the Ookla speedtest CLI: a full path, or a name looked up on the machine PATH.</summary>
    public string SpeedtestPath { get; init; } = "speedtest";

    /// <summary>
    /// Gets a value indicating whether <c>--accept-license --accept-gdpr</c> is passed. The service account has never
    /// accepted Ookla's terms, so without these the CLI waits for an answer and times out.
    /// </summary>
    public bool AcceptSpeedtestLicense { get; init; } = true;

    /// <summary>Gets how long a test may run before it is stopped, in seconds.</summary>
    public int SpeedtestTimeoutSeconds { get; init; } = 180;

    /// <summary>Gets the Home Assistant base URL, for example <c>http://homeassistant.local:8123</c>. Empty turns updates off.</summary>
    public string HomeAssistantUrl { get; init; } = string.Empty;

    /// <summary>Gets the <c>input_number</c> entity that receives the download speed. Required when <see cref="HomeAssistantUrl"/> is set.</summary>
    public string DownloadEntityId { get; init; } = string.Empty;

    /// <summary>Gets the <c>input_number</c> entity that receives the upload speed. Required when <see cref="HomeAssistantUrl"/> is set.</summary>
    public string UploadEntityId { get; init; } = string.Empty;

    /// <summary>Checks the settings.</summary>
    /// <returns>Why the settings are invalid, or <see langword="null"/> when they are valid.</returns>
    public string? Validate()
    {
        if (IntervalMinutes is < MinIntervalMinutes or > MaxIntervalMinutes)
        {
            return string.Create(CultureInfo.CurrentCulture, $"The test interval must be between {MinIntervalMinutes} and {MaxIntervalMinutes} minutes.");
        }

        if (SpeedtestTimeoutSeconds is < MinTimeoutSeconds or > MaxTimeoutSeconds)
        {
            return string.Create(CultureInfo.CurrentCulture, $"The speed test timeout must be between {MinTimeoutSeconds} and {MaxTimeoutSeconds} seconds.");
        }

        if (string.IsNullOrWhiteSpace(SpeedtestPath))
        {
            return "The speedtest program is required.";
        }

        if (string.IsNullOrWhiteSpace(HomeAssistantUrl))
        {
            return null;
        }

        if (!Uri.TryCreate(HomeAssistantUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return "The Home Assistant URL must start with http:// or https://.";
        }

        if (string.IsNullOrWhiteSpace(DownloadEntityId) || string.IsNullOrWhiteSpace(UploadEntityId))
        {
            return "The download and upload entities are required when Home Assistant is set.";
        }

        return null;
    }

    /// <summary>Returns a copy with whitespace trimmed and the URL's trailing slash removed.</summary>
    /// <returns>The tidied settings.</returns>
    public MonitorSettings Normalize() => this with
    {
        SpeedtestPath = SpeedtestPath.Trim(),
        HomeAssistantUrl = HomeAssistantUrl.Trim().TrimEnd('/'),
        DownloadEntityId = DownloadEntityId.Trim(),
        UploadEntityId = UploadEntityId.Trim(),
    };
}
