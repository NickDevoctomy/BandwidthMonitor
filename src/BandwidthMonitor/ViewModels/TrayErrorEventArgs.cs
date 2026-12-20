namespace BandwidthMonitor.ViewModels;

/// <summary>
/// An error to show as a notification from the tray icon.
/// </summary>
public sealed class TrayErrorEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TrayErrorEventArgs"/> class.
    /// </summary>
    /// <param name="title">The notification's title.</param>
    /// <param name="message">The notification's text.</param>
    public TrayErrorEventArgs(string title, string message)
    {
        Title = title;
        Message = message;
    }

    /// <summary>Gets the notification's title.</summary>
    public string Title { get; }

    /// <summary>Gets the notification's text.</summary>
    public string Message { get; }
}
