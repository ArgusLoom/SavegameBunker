using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The figures of one running operation: percent, bytes, rate and time left, from the reports the engine sends
/// and the clock it is given (APP-05, PA-09). It knows nothing of texts; the band words what it holds.
/// </summary>
/// <remarks>
/// The engine reports no rate (its contract says the consumer derives it), so the rate is the bytes moved between
/// the oldest report still inside a ten-second window and the newest, and it exists only once those two are at
/// least a second apart. Hashing and packing each count the whole set, so a new phase starts a new window and
/// a new percent. Every figure is null when it cannot be told: a total of zero has no percent and no division,
/// a pause makes the rate fall, and a count that moves backwards is read as no progress, never as a negative rate.
/// </remarks>
internal sealed class ProgressMeter
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MinimumSpan = TimeSpan.FromSeconds(1);

    private readonly TimeProvider _clock;
    private readonly List<(DateTimeOffset At, long Bytes)> _samples = [];
    private OperationPhase? _phase;

    /// <summary>Creates a meter that reads time from <paramref name="clock"/>.</summary>
    public ProgressMeter(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>The phase of the last report, or null before the first one.</summary>
    public OperationPhase? Phase => _phase;

    /// <summary>Bytes done in the current phase.</summary>
    public long BytesDone { get; private set; }

    /// <summary>Bytes to do in the current phase; 0 means the engine does not know.</summary>
    public long BytesTotal { get; private set; }

    /// <summary>True when the last report said it was the final one of its operation.</summary>
    public bool IsFinal { get; private set; }

    /// <summary>The share done, 0 to 100, or null when the total is unknown.</summary>
    public double? Percent => BytesTotal > 0 ? Math.Min(100d, BytesDone * 100d / BytesTotal) : null;

    /// <summary>
    /// The bytes per second over the window, or null until two reports at least a second apart exist. Never
    /// negative and never infinite.
    /// </summary>
    public double? BytesPerSecond
    {
        get
        {
            if (_samples.Count < 2)
            {
                return null;
            }

            (DateTimeOffset firstAt, long firstBytes) = _samples[0];
            (DateTimeOffset lastAt, long lastBytes) = _samples[^1];
            TimeSpan span = lastAt - firstAt;
            return span < MinimumSpan ? null : Math.Max(0, lastBytes - firstBytes) / span.TotalSeconds;
        }
    }

    /// <summary>The time left at the current rate, or null when the rate or the total is unknown.</summary>
    public TimeSpan? TimeLeft
    {
        get
        {
            if (BytesTotal <= 0 || BytesPerSecond is not { } rate)
            {
                return null;
            }

            long left = Math.Max(0, BytesTotal - BytesDone);
            return left == 0 ? TimeSpan.Zero : rate > 0 ? TimeSpan.FromSeconds(left / rate) : null;
        }
    }

    /// <summary>Takes a report of the running operation. A report of a new phase starts the figures over.</summary>
    public void Report(OperationProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        if (_phase != progress.Phase)
        {
            _samples.Clear();
            _phase = progress.Phase;
        }

        BytesDone = progress.BytesDone;
        BytesTotal = progress.BytesTotal;
        IsFinal = progress.IsFinal;

        DateTimeOffset now = _clock.GetUtcNow();
        _samples.Add((now, progress.BytesDone));

        // One sample older than the window stays as the left end of the span; anything before it goes.
        while (_samples.Count > 2 && now - _samples[1].At >= Window)
        {
            _samples.RemoveAt(0);
        }
    }

    /// <summary>Forgets everything, for the next operation.</summary>
    public void Reset()
    {
        _samples.Clear();
        _phase = null;
        BytesDone = 0;
        BytesTotal = 0;
        IsFinal = false;
    }
}
