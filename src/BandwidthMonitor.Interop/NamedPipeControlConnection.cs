using System.Diagnostics.CodeAnalysis;
using System.IO.Pipes;
using System.Security.Claims;
using System.Security.Principal;
using System.Text;

namespace BandwidthMonitor.Interop;

/// <summary>
/// One connection to the control pipe, with the client identified through impersonation.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Thin named pipe adapter; exercised by running the service and tray app.")]
internal sealed class NamedPipeControlConnection : Core.Control.IControlConnection
{
    private static readonly string AdministratorsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null).Value;
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly NamedPipeServerStream _pipe;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;

    public NamedPipeControlConnection(NamedPipeServerStream pipe)
    {
        _pipe = pipe;
        _reader = new StreamReader(pipe, Utf8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        _writer = new StreamWriter(pipe, Utf8, leaveOpen: true) { AutoFlush = true };
    }

    public Task<string?> ReadLineAsync(CancellationToken cancellationToken) => _reader.ReadLineAsync(cancellationToken).AsTask();

    public Task WriteLineAsync(string line, CancellationToken cancellationToken) => _writer.WriteLineAsync(line.AsMemory(), cancellationToken);

    /// <summary>
    /// A UAC-filtered administrator has the Administrators group as deny-only, so both enabled and deny-only
    /// membership count.
    /// </summary>
    public bool IsCallerAdministrator()
    {
        var isAdministrator = false;
        try
        {
            _pipe.RunAsClient(() =>
            {
                using var identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);

                // Without impersonation GetCurrent returns the service's own token: never trust that.
                if (identity.ImpersonationLevel == TokenImpersonationLevel.None)
                {
                    return;
                }

                isAdministrator = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator) ||
                    identity.Claims.Any(c => c.Type == ClaimTypes.DenyOnlySid && c.Value == AdministratorsSid);
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }

        return isAdministrator;
    }

    public async ValueTask DisposeAsync()
    {
        _reader.Dispose();
        await _writer.DisposeAsync().ConfigureAwait(false);
        await _pipe.DisposeAsync().ConfigureAwait(false);
    }
}
