namespace BandwidthMonitor.Core.Native;

/// <summary>
/// What a program wrote and how it exited.
/// </summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="StandardOutput">Everything written to standard output.</param>
/// <param name="StandardError">Everything written to standard error.</param>
public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
