using System.Diagnostics.CodeAnalysis;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using BandwidthMonitor.Core.Control;

namespace BandwidthMonitor.Interop;

/// <summary>
/// <see cref="IControlTransport"/> over the local named pipe.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Thin named pipe adapter; exercised by running the service and tray app.")]
public sealed class NamedPipeControlTransport : IControlTransport
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <inheritdoc />
    public async Task<string> SendAsync(string requestLine, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        try
        {
            // Identification lets the service check who is asking, and nothing more.
            var pipe = new NamedPipeClientStream(".", NamedPipeControlListener.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
            await using (pipe.ConfigureAwait(false))
            {
                await pipe.ConnectAsync(timeoutCts.Token).ConfigureAwait(false);
                using var reader = new StreamReader(pipe, Utf8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                var writer = new StreamWriter(pipe, Utf8, leaveOpen: true) { AutoFlush = true };
                await using (writer.ConfigureAwait(false))
                {
                    await writer.WriteLineAsync(requestLine.AsMemory(), timeoutCts.Token).ConfigureAwait(false);
                    return await reader.ReadLineAsync(timeoutCts.Token).ConfigureAwait(false)
                        ?? throw new IOException("The service closed the connection without replying.");
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The service did not answer in time.");
        }
    }
}
