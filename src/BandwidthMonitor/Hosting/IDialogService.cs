namespace BandwidthMonitor.Hosting;

/// <summary>
/// Opens the tray app's dialogs.
/// </summary>
public interface IDialogService
{
    /// <summary>Shows the Settings dialog, or brings it forward if it is already open.</summary>
    void ShowSettings();

    /// <summary>Asks the user to pick a program.</summary>
    /// <param name="currentPath">The program currently set, used as the starting point.</param>
    /// <returns>The chosen file's full path, or <see langword="null"/> if the user cancelled.</returns>
    string? PickProgram(string currentPath);
}
