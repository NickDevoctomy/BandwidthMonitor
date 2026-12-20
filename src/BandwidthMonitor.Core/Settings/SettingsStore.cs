using System.IO.Abstractions;
using System.Text.Json;

namespace BandwidthMonitor.Core.Settings;

/// <summary>
/// Default <see cref="ISettingsStore"/>: an indented JSON file.
/// </summary>
public sealed class SettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly IFileSystem _fileSystem;
    private readonly IAppPaths _paths;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsStore"/> class.
    /// </summary>
    /// <param name="fileSystem">The file system.</param>
    /// <param name="paths">Where the settings file lives.</param>
    public SettingsStore(IFileSystem fileSystem, IAppPaths paths)
    {
        _fileSystem = fileSystem;
        _paths = paths;
    }

    /// <inheritdoc />
    public MonitorSettings Load()
    {
        if (!_fileSystem.File.Exists(_paths.SettingsFile))
        {
            return new MonitorSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<MonitorSettings>(_fileSystem.File.ReadAllText(_paths.SettingsFile), JsonOptions)
                ?? new MonitorSettings();
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{_paths.SettingsFile} is not valid JSON: {ex.Message}", ex);
        }
    }

    /// <inheritdoc />
    public void Save(MonitorSettings settings)
    {
        _fileSystem.Directory.CreateDirectory(_paths.DataDirectory);
        _fileSystem.File.WriteAllText(_paths.SettingsFile, JsonSerializer.Serialize(settings, JsonOptions));
    }
}
