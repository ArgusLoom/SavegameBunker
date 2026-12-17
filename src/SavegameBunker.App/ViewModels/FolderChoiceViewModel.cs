using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the first-backup dialog: the folder text, Browse, and one status line that says what the live check found.
/// It holds no wording: the status text arrives worded in <see cref="FolderCheck"/>.
/// </summary>
internal sealed partial class FolderChoiceViewModel : ObservableObject
{
    private readonly Func<string, CancellationToken, Task<FolderCheck>> _check;
    private readonly Func<string?, Task<string?>> _pick;
    private readonly IUiDispatcher _ui;

    /// <summary>
    /// Creates the content. <paramref name="check"/> looks at a folder text and runs off the UI thread; <paramref name="pick"/> asks for
    /// a folder starting at the text that is typed now.
    /// </summary>
    public FolderChoiceViewModel(Func<string, CancellationToken, Task<FolderCheck>> check, Func<string?, Task<string?>> pick, IUiDispatcher ui)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(pick);
        ArgumentNullException.ThrowIfNull(ui);
        _check = check;
        _pick = pick;
        _ui = ui;
        UseState = new DialogButtonState { IsEnabled = false };
        BrowseCommand = new AsyncRelayCommand(() => Task.CompletedTask);
    }

    /// <summary>The text of the folder field.</summary>
    [ObservableProperty]
    public partial string Folder { get; set; } = string.Empty;

    /// <summary>What the live check says about the folder, worded; null while there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? StatusText { get; private set; }

    /// <summary>The colour role of <see cref="StatusText"/>: Ok for a usable folder, Bad for a refused one.</summary>
    [ObservableProperty]
    public partial BandTone StatusTone { get; private set; } = BandTone.Mute;

    /// <summary>Whether Use this folder may be pressed; the dialog's button follows it.</summary>
    public DialogButtonState UseState { get; }

    /// <summary>Opens the folder picker and puts the answer in <see cref="Folder"/>.</summary>
    public AsyncRelayCommand BrowseCommand { get; }

    /// <summary>Completed when the live check of the text typed now has been applied or dropped, for a test to wait for.</summary>
    internal Task Settled { get; private set; } = Task.CompletedTask;
}
