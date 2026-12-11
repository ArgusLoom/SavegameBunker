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
/// <para>
/// Decision D-P1: a time-only throttle drops nearly every report of a fast pack, so a user would see a
/// progress bar jump from nothing to done. A producer may therefore opt into a byte step with
/// <c>stepsPerPhase</c>: a report is also forwarded when <see cref="OperationProgress.BytesDone"/> has
/// advanced by at least one <c>stepsPerPhase</c>-th of <see cref="OperationProgress.BytesTotal"/> since the
/// last forwarded report, which bounds a phase to about <c>stepsPerPhase</c> reports whatever the file
/// count. The end of a phase is likewise stated by the producer with <see cref="ReportPhaseEnd"/>, never
/// guessed from <c>BytesDone == BytesTotal</c>, so the throttle contract above is unchanged and the step
/// is off (0) unless asked for.
/// </para>
/// </remarks>
internal sealed class ProgressThrottle
{
    private readonly IProgress<OperationProgress>? _sink;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _interval;
    private readonly int _stepsPerPhase;
    private readonly object _gate = new();
    private bool _hasForwarded;
    private OperationPhase _lastPhase;
    private long _lastTimestamp;
    private long _lastBytes;

    /// <summary>Creates a throttle in front of <paramref name="sink"/>; a null sink makes <see cref="Report"/> a no-op.</summary>
    public ProgressThrottle(IProgress<OperationProgress>? sink, TimeProvider timeProvider, TimeSpan interval)
        : this(sink, timeProvider, interval, 0)
    {
    }

    /// <summary>
    /// Creates a throttle that also forwards by byte step. <paramref name="stepsPerPhase"/> 0 is off and
    /// behaves exactly as the three-argument constructor.
    /// </summary>
    /// <param name="sink">Receives the forwarded reports, or null.</param>
    /// <param name="timeProvider">The clock; a test passes a fake one.</param>
    /// <param name="interval">The most one report per interval is forwarded, apart from the special reports.</param>
    /// <param name="stepsPerPhase">A report is also forwarded after an advance of one step of this many per phase total; 0 for none.</param>
    public ProgressThrottle(IProgress<OperationProgress>? sink, TimeProvider timeProvider, TimeSpan interval, int stepsPerPhase)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentOutOfRangeException.ThrowIfNegative(stepsPerPhase);
        _sink = sink;
        _timeProvider = timeProvider;
        _interval = interval;
        _stepsPerPhase = stepsPerPhase;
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
                || _timeProvider.GetElapsedTime(_lastTimestamp, now) >= _interval
                || AdvancedByAStep(value);
            if (!forward)
                return;

            Forward(value, now);
        }
    }

    /// <summary>
    /// Forwards <paramref name="value"/> unconditionally: the producer states that its phase has ended, so
    /// the last report of the phase reaches the sink whatever the interval and the byte step say. It is
    /// not <see cref="OperationProgress.IsFinal"/>, which ends the whole operation, and nothing is inferred
    /// from the byte counts.
    /// </summary>
    public void ReportPhaseEnd(OperationProgress value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (_sink is null)
            return;

        lock (_gate)
        {
            Forward(value, _timeProvider.GetTimestamp());
        }
    }

    // With steps on and a known total, one step of the total since the last forwarded report; never less than one byte.
    private bool AdvancedByAStep(OperationProgress value) =>
        _stepsPerPhase > 0
        && value.BytesTotal > 0
        && value.BytesDone - _lastBytes >= Math.Max(1, value.BytesTotal / _stepsPerPhase);

    private void Forward(OperationProgress value, long now)
    {
        _hasForwarded = true;
        _lastPhase = value.Phase;
        _lastTimestamp = now;
        _lastBytes = value.BytesDone;
        _sink!.Report(value);
    }
}
