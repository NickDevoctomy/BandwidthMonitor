namespace BandwidthMonitor.Core.Control;

/// <summary>
/// One client connection to the service's control pipe.
/// </summary>
public interface IControlConnection : IAsyncDisposable
{
    /// <summary>Reads the request line.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The line, or <see langword="null"/> if the client closed the connection.</returns>
    Task<string?> ReadLineAsync(CancellationToken cancellationToken);

    /// <summary>Writes the response line.</summary>
    /// <param name="line">The line, without a line break.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the line is written.</returns>
    Task WriteLineAsync(string line, CancellationToken cancellationToken);

    /// <summary>Checks whether the client is a member of the local Administrators group, elevated or not.
    /// Call after <see cref="ReadLineAsync"/>.</summary>
    /// <returns><see langword="true"/> for an administrator; <see langword="false"/> otherwise, or if the client can't be identified.</returns>
    bool IsCallerAdministrator();
}
