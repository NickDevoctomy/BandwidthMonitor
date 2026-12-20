using System.Threading.Channels;
using BandwidthMonitor.Core.Settings;

namespace BandwidthMonitor.Core.Monitoring;

/// <summary>
/// Default <see cref="IMonitorScheduler"/>. Each test is due one interval after the previous one started.
/// A settings change re-times the next test from the last start.
/// </summary>
public sealed class MonitorScheduler : IMonitorScheduler, IDisposable
{
    private readonly ISettingsProvider _settings;
    private readonly IMonitorState _state;
    private readonly ITestCycle _cycle;
    private readonly TimeProvider _time;
    private readonly Channel<Signal> _signals = Channel.CreateUnbounded<Signal>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>
    /// Initializes a new instance of the <see cref="MonitorScheduler"/> class.
    /// </summary>
    /// <param name="settings">The current settings.</param>
    /// <param name="state">Where the next test time is recorded.</param>
    /// <param name="cycle">Runs one test.</param>
    /// <param name="time">The clock and timers.</param>
    public MonitorScheduler(ISettingsProvider settings, IMonitorState state, ITestCycle cycle, TimeProvider time)
    {
        _settings = settings;
        _state = state;
        _cycle = cycle;
        _time = time;
        _settings.Changed += OnSettingsChanged;
    }

    private enum Signal
    {
        RunNow,
        Reschedule,
    }

    /// <inheritdoc />
    public bool RequestRun() => !_state.TestRunning && _signals.Writer.TryWrite(Signal.RunNow);

    /// <inheritdoc />
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        DateTimeOffset? lastStart = null;
        var next = _settings.Current.RunOnStart ? _time.GetLocalNow() : _time.GetLocalNow() + Interval();

        while (!stoppingToken.IsCancellationRequested)
        {
            _state.SetNextTest(next);
            Signal? signal;
            try
            {
                signal = await WaitAsync(next, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            if (signal == Signal.Reschedule)
            {
                next = (lastStart ?? _time.GetLocalNow()) + Interval();
                continue;
            }

            lastStart = _time.GetLocalNow();
            await _cycle.RunAsync(stoppingToken).ConfigureAwait(false);

            // Requests that arrived during the test are dropped; a settings change still counts.
            while (_signals.Reader.TryRead(out _))
            {
            }

            next = lastStart.Value + Interval();
            var now = _time.GetLocalNow();
            if (next < now)
            {
                next = now + Interval();
            }
        }
    }

    /// <inheritdoc />
    public void Dispose() => _settings.Changed -= OnSettingsChanged;

    private TimeSpan Interval() => TimeSpan.FromMinutes(_settings.Current.IntervalMinutes);

    private void OnSettingsChanged(object? sender, EventArgs e) => _signals.Writer.TryWrite(Signal.Reschedule);

    private async Task<Signal?> WaitAsync(DateTimeOffset due, CancellationToken stoppingToken)
    {
        var delay = due - _time.GetLocalNow();
        if (delay <= TimeSpan.Zero)
        {
            return null;
        }

        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var read = _signals.Reader.ReadAsync(waitCts.Token).AsTask();
        var timer = Task.Delay(delay, _time, waitCts.Token);
        var finished = await Task.WhenAny(read, timer).ConfigureAwait(false);
        await waitCts.CancelAsync().ConfigureAwait(false);
        stoppingToken.ThrowIfCancellationRequested();

        if (read.IsCompletedSuccessfully)
        {
            return read.Result;
        }

        await finished.ConfigureAwait(false);
        return null;
    }
}
