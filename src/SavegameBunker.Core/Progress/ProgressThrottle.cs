namespace SavegameBunker.Core.Progress;

/// <summary>RED stub: forwards every report.</summary>
internal sealed class ProgressThrottle
{
    private readonly IProgress<OperationProgress>? _sink;

    public ProgressThrottle(IProgress<OperationProgress>? sink, TimeProvider timeProvider, TimeSpan interval)
    {
        _sink = sink;
    }

    public void Report(OperationProgress value) => _sink?.Report(value);
}
