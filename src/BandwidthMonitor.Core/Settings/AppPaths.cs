namespace BandwidthMonitor.Core.Settings;

/// <summary>
/// Default <see cref="IAppPaths"/>, rooted at a given data folder.
/// </summary>
public sealed class AppPaths : IAppPaths
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AppPaths"/> class.
    /// </summary>
    /// <param name="dataDirectory">The data folder.</param>
    public AppPaths(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        DataDirectory = dataDirectory;
    }

    /// <inheritdoc />
    public string DataDirectory { get; }

    /// <inheritdoc />
    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    /// <inheritdoc />
    public string StateFile => Path.Combine(DataDirectory, "state.json");

    /// <inheritdoc />
    public string LogDirectory => Path.Combine(DataDirectory, "Logs");
}
