namespace BandwidthMonitor.Core.Native;

/// <summary>
/// A program could not be started (not found, not executable, access denied).
/// </summary>
public sealed class ProcessStartException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProcessStartException"/> class.
    /// </summary>
    public ProcessStartException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcessStartException"/> class.
    /// </summary>
    /// <param name="message">Why the program could not be started.</param>
    public ProcessStartException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcessStartException"/> class.
    /// </summary>
    /// <param name="message">Why the program could not be started.</param>
    /// <param name="innerException">The underlying error.</param>
    public ProcessStartException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
