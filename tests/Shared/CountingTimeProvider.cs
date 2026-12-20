using Microsoft.Extensions.Time.Testing;

namespace BandwidthMonitor.UnitTests.TestDoubles;

/// <summary>
/// A fake clock that counts the timers created, so a test can advance time only once the code under test is waiting.
/// </summary>
/// <remarks>
/// Advancing a <see cref="FakeTimeProvider"/> before the timer exists has no effect on it, so a test that advances as
/// soon as it sees some earlier side effect races the code it is testing.
/// </remarks>
public sealed class CountingTimeProvider : FakeTimeProvider
{
    private int _timersCreated;

    public CountingTimeProvider()
    {
    }

    public CountingTimeProvider(DateTimeOffset start)
        : base(start)
    {
    }

    public int TimersCreated => Volatile.Read(ref _timersCreated);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        Interlocked.Increment(ref _timersCreated);
        return timer;
    }
}
