namespace SavegameBunker.Core.Progress;

/// <summary>
/// Throttles progress at the producer (CONT-07): it forwards the first report, every phase change and
/// every report the producer marked <see cref="OperationProgress.IsFinal"/>, and otherwise at most one
/// report per interval, so the UI is never flooded however often the engine reports.
/// </summary>
/// <remarks>
/// Time comes from the injected <see cref="TimeProvider"/> (<c>GetTimestamp</c>/<c>GetElapsedTime</c>),
/// so a test advances a fake clock instead of waiting. The interval is measured from the last
/// <em>forwarded</em> report. Finality is never inferred from the byte counts: <c>0/0</c> is an unknown
/// total and <c>n/n</c> can occur mid-phase. One throttle serves one operation. Forwarding happens
/// under the lock so reports reach the sink in the order they were reported.
/// </remarks>
internal sealed class ProgressThrottle
{
    private readonly IProgress<OperationProgress>? _sink;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _interval;
    private readonly object _gate = new();
    private bool _hasForwarded;
    private OperationPhase _lastPhase;
    private long _lastTimestamp;

    /// <summary>Creates a throttle in front of <paramref name="sink"/>; a null sink makes <see cref="Report"/> a no-op.</summary>
    public ProgressThrottle(IProgress<OperationProgress>? sink, TimeProvider timeProvider, TimeSpan interval)
        : this(sink, timeProvider, interval, 0)
    {
    }

    /// <summary>Scaffold for the step rule; the rule itself follows.</summary>
    public ProgressThrottle(IProgress<OperationProgress>? sink, TimeProvider timeProvider, TimeSpan interval, int stepsPerPhase)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentOutOfRangeException.ThrowIfNegative(stepsPerPhase);
        _sink = sink;
        _timeProvider = timeProvider;
        _interval = interval;
    }

    /// <summary>Scaffold; the producer-stated phase end follows.</summary>
    public void ReportPhaseEnd(OperationProgress value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _ = _sink;
    }

    /// <summary>Forwards <paramref name="value"/> to the sink, or drops it when it is inside the interval and not special.</summary>
    public void Report(OperationProgress value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (_sink is null)
            return;

        lock (_gate)
        {
            long now = _timeProvider.GetTimestamp();
            bool forward = !_hasForwarded
                || value.IsFinal
                || value.Phase != _lastPhase
                || _timeProvider.GetElapsedTime(_lastTimestamp, now) >= _interval;
            if (!forward)
                return;

            _hasForwarded = true;
            _lastPhase = value.Phase;
            _lastTimestamp = now;
            _sink.Report(value);
        }
    }
}
