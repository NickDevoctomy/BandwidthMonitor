using System.IO.Abstractions;
using System.Text.Json;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// Default <see cref="IResultStore"/>: a JSON file.
/// </summary>
public sealed class ResultStore : IResultStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly IFileSystem _fileSystem;
    private readonly IAppPaths _paths;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResultStore"/> class.
    /// </summary>
    /// <param name="fileSystem">The file system.</param>
    /// <param name="paths">Where the file lives.</param>
    public ResultStore(IFileSystem fileSystem, IAppPaths paths)
    {
        _fileSystem = fileSystem;
        _paths = paths;
    }

    /// <inheritdoc />
    public SavedResult? Load()
    {
        if (!_fileSystem.File.Exists(_paths.StateFile))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<SavedResult>(_fileSystem.File.ReadAllText(_paths.StateFile), JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public void Save(SavedResult result)
    {
        _fileSystem.Directory.CreateDirectory(_paths.DataDirectory);
        _fileSystem.File.WriteAllText(_paths.StateFile, JsonSerializer.Serialize(result, JsonOptions));
    }
}
