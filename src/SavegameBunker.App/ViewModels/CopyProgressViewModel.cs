using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the copy dialog (UI-SPEC section 9, artboard 32): the progress line, a determinate bar and the caption that says
/// nothing is removed from the old folder. The line reads like the band's: the backups and bytes done, the rate and the time left, each
/// part left out while it is not known.
/// </summary>
internal sealed partial class CopyProgressViewModel : ObservableObject
{
    /// <summary>Creates the content; <paramref name="note"/> is the caption under the bar.</summary>
    public CopyProgressViewModel(TimeProvider clock, string note)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(note);
        Note = note;
        Line = string.Empty;
    }

    /// <summary>The progress line.</summary>
    [ObservableProperty]
    public partial string Line { get; private set; }

    /// <summary>The share done, 0 to 100.</summary>
    [ObservableProperty]
    public partial double Percent { get; private set; }

    /// <summary>True once the total is known, so the bar is determinate.</summary>
    [ObservableProperty]
    public partial bool IsKnown { get; private set; }

    /// <summary>The caption under the bar.</summary>
    public string Note { get; }

    /// <summary>Takes one report of the copy; call it on the UI thread.</summary>
    public void Report(OperationProgress progress) => Percent = progress is null ? Percent : 0;
}
