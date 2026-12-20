namespace BandwidthMonitor.Core.SpeedTest;

/// <summary>
/// A speed test failed; the message says why, in words for the tray balloon.
/// </summary>
public sealed class SpeedTestException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SpeedTestException"/> class.
    /// </summary>
    public SpeedTestException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeedTestException"/> class.
    /// </summary>
    /// <param name="message">Why the test failed.</param>
    public SpeedTestException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeedTestException"/> class.
    /// </summary>
    /// <param name="message">Why the test failed.</param>
    /// <param name="innerException">The underlying error.</param>
    public SpeedTestException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
