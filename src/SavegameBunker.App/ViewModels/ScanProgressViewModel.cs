using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.ViewModels;

/// <summary>The content of the scanning dialog (stub).</summary>
internal sealed class ScanProgressViewModel : IProgress<ScanProgress>
{
    public string Line { get; } = string.Empty;

    public string? Current { get; }

    public double Percent { get; }

    public bool IsIndeterminate { get; } = true;

    public void Report(ScanProgress value)
    {
    }
}
