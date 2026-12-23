using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the scanning dialog (UI-SPEC section 9): how many games of the bundled table are checked, how many were found, and the
/// game that is looked at. It is also the sink of the scan. The scan reports from its own threads, inside its lock and twice for each
/// folder, so a report never waits: at most one post to the UI thread is under way, and it takes the newest report.
/// </summary>
internal sealed partial class ScanProgressViewModel : ObservableObject, IProgress<ScanProgress>
{
    private readonly IUiDispatcher _ui;
    private readonly int _tableSize;
    private ScanProgress? _newest;
    private volatile bool _closed;

    /// <summary>Creates the content; <paramref name="tableSize"/> is the number of games of the bundled table.</summary>
    public ScanProgressViewModel(IUiDispatcher ui, int tableSize)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tableSize);
        _ui = ui;
        _tableSize = tableSize;
    }

    /// <summary>The line with the counts; empty until the first report, so no wrong figure is shown before it.</summary>
    [ObservableProperty]
    public partial string Line { get; private set; } = string.Empty;

    /// <summary>"Checking" and the game, or null until the first report.</summary>
    [ObservableProperty]
    public partial string? Current { get; private set; }

    /// <summary>The share of the table that is checked, 0 to 100.</summary>
    [ObservableProperty]
    public partial double Percent { get; private set; }

    /// <summary>True until the first report, so the bar moves without a value.</summary>
    [ObservableProperty]
    public partial bool IsIndeterminate { get; private set; } = true;

    /// <inheritdoc />
    public void Report(ScanProgress value)
    {
        if (!_closed && Interlocked.Exchange(ref _newest, value) is null)
        {
            _ui.Post(Show);
        }
    }

    /// <summary>Ends the reports: one that arrives from now on, or still waits for the UI thread, changes nothing. Callable from any thread.</summary>
    public void Close() => _closed = true;

    private void Show()
    {
        if (Interlocked.Exchange(ref _newest, null) is not { } newest || _closed)
        {
            return;
        }

        // The scan counts only the folders it walks. The other entries of the table (in the list already, shared, not usable here) were
        // looked at before the first report, so they count as checked.
        int done = newest.Checked + (_tableSize - newest.Total);
        CultureInfo culture = CultureInfo.CurrentCulture;
        Line = ShellViewModel.Format(
            Strings.Find_Progress, SizeFormat.Count(done, culture), SizeFormat.Count(_tableSize, culture), SizeFormat.Count(newest.Found, culture));
        Current = newest.Current is { } game ? ShellViewModel.Format(Strings.Find_Checking, game) : null;
        Percent = Math.Floor(100d * done / _tableSize);
        IsIndeterminate = false;
    }
}
