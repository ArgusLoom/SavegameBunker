using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the copy dialog (UI-SPEC section 9, artboard 32): the progress line, a determinate bar and the caption that says
/// nothing is removed from the old folder. The line reads like the band's: the backups and bytes done, the rate and the time left, each
/// part left out while it is not known.
/// </summary>
internal sealed partial class CopyProgressViewModel : ObservableObject
{
    private readonly ProgressMeter _meter;

    /// <summary>Creates the content; <paramref name="note"/> is the caption under the bar.</summary>
    public CopyProgressViewModel(TimeProvider clock, string note)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(note);
        _meter = new ProgressMeter(clock);
        Note = note;
        Line = Strings.RootChange_Copying_Start;
    }

    /// <summary>The progress line.</summary>
    [ObservableProperty]
    public partial string Line { get; private set; }

    /// <summary>The share done, 0 to 100.</summary>
    [ObservableProperty]
    public partial double Percent { get; private set; }

    /// <summary>True once the total is known, so the bar is determinate; before that it moves without a value.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIndeterminate))]
    public partial bool IsKnown { get; private set; }

    /// <summary>True until the total is known.</summary>
    public bool IsIndeterminate => !IsKnown;

    /// <summary>The caption under the bar.</summary>
    public string Note { get; }

    /// <summary>Takes one report of the copy; call it on the UI thread.</summary>
    public void Report(OperationProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        _meter.Report(progress);
        CultureInfo culture = CultureInfo.CurrentCulture;
        List<string> parts = [];
        if (progress.ItemsDone is { } done && progress.ItemsTotal is { } total)
        {
            parts.Add(string.Format(culture, CompositeFormat.Parse(Strings.RootChange_Copying_Items), SizeFormat.Count(done, culture), SizeFormat.Count(total, culture)));
        }

        if (_meter.BytesTotal > 0)
        {
            parts.Add(string.Format(culture, CompositeFormat.Parse(Strings.Progress_Of), SizeFormat.Describe(_meter.BytesDone, culture), SizeFormat.Describe(_meter.BytesTotal, culture)));
        }

        if (_meter.BytesPerSecond is { } rate)
        {
            parts.Add(VerdictBandViewModel.Rate(rate, culture));
        }

        if (_meter.TimeLeft is { } left && left > TimeSpan.Zero)
        {
            parts.Add(VerdictBandViewModel.TimeLeft(left, culture));
        }

        if (parts.Count > 0)
        {
            Line = string.Join(" \u00B7 ", parts);
        }

        IsKnown = _meter.Percent is not null;
        Percent = Math.Floor(_meter.Percent ?? 0);
    }
}
