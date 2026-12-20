namespace BandwidthMonitor.Core.Native;

/// <summary>
/// The Home Assistant access token, kept in the current account's Windows Credential Manager.
/// </summary>
/// <remarks>
/// The tray app's copy is in the signed-in user's store; the service's copy is in LocalSystem's store.
/// The token is never written to a file the app owns.
/// </remarks>
public interface ITokenStore
{
    /// <summary>Reads the token.</summary>
    /// <returns>The token, or <see langword="null"/> if none is stored.</returns>
    string? Read();

    /// <summary>Stores the token, replacing any existing one.</summary>
    /// <param name="token">The token.</param>
    void Write(string token);

    /// <summary>Removes the token, if there is one.</summary>
    void Delete();
}
