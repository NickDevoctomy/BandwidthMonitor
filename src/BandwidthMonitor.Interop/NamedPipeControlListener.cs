using System.Diagnostics.CodeAnalysis;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using BandwidthMonitor.Core.Control;

namespace BandwidthMonitor.Interop;

/// <summary>
/// <see cref="IControlListener"/> over a local named pipe. Interactive users may connect; network clients may not.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Thin named pipe adapter; exercised by running the service and tray app.")]
public sealed class NamedPipeControlListener : IControlListener
{
    /// <summary>The pipe's name.</summary>
    public const string PipeName = "BandwidthMonitor.Control";

    private readonly PipeSecurity _security = CreateSecurity();

    /// <inheritdoc />
    public async Task<IControlConnection> AcceptAsync(CancellationToken cancellationToken)
    {
        var pipe = NamedPipeServerStreamAcl.Create(
            PipeName,
            PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            inBufferSize: 0,
            outBufferSize: 0,
            _security);
        try
        {
            await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return new NamedPipeControlConnection(pipe);
    }

    private static PipeSecurity CreateSecurity()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));

        // The account the service runs as: LocalSystem when installed, the developer when run from a console.
        using var self = WindowsIdentity.GetCurrent();
        security.AddAccessRule(new PipeAccessRule(self.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        return security;
    }
}
