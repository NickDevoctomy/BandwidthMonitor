namespace BandwidthMonitor.Core.Hosting;

/// <summary>
/// A named-mutex <see cref="ISingleInstanceGuard"/>.
/// </summary>
public sealed class SingleInstanceGuard : ISingleInstanceGuard
{
    private readonly string _name;
    private Mutex? _mutex;

    /// <summary>
    /// Initializes a new instance of the <see cref="SingleInstanceGuard"/> class.
    /// </summary>
    /// <param name="name">The mutex name, for example <c>Local\BandwidthMonitor</c>.</param>
    public SingleInstanceGuard(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _name = name;
    }

    /// <inheritdoc />
    public bool TryAcquire()
    {
        if (_mutex is not null)
        {
            return true;
        }

        var mutex = new Mutex(initiallyOwned: true, _name, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return false;
        }

        _mutex = mutex;
        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_mutex is null)
        {
            return;
        }

        _mutex.ReleaseMutex();
        _mutex.Dispose();
        _mutex = null;
    }
}
