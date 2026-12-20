namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// Reads and writes <see cref="Settings.IAppPaths.StateFile"/>.
/// </summary>
public interface IResultStore
{
    /// <summary>Reads the last result.</summary>
    /// <returns>The result, or <see langword="null"/> if there is none or it can't be read.</returns>
    SavedResult? Load();

    /// <summary>Writes the last result.</summary>
    /// <param name="result">The result.</param>
    void Save(SavedResult result);
}
