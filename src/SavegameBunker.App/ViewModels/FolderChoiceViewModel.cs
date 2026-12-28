using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the first-backup dialog: the folder text, Browse, and one status line that says what the live check found.
/// Apart from "Checking…" it holds no wording: the status text arrives worded in <see cref="FolderCheck"/>. Each change of the text starts a check off
/// the UI thread; an answer for text that is no longer there is dropped, so a slow share cannot overwrite the answer for what
/// the player typed since (T-07-26).
/// </summary>
internal sealed partial class FolderChoiceViewModel : ObservableObject
{
    private readonly Func<string, CancellationToken, Task<FolderCheck>> _check;
    private readonly Func<string?, Task<string?>> _pick;
    private readonly IUiDispatcher _ui;
    private CancellationTokenSource? _running;
    private int _generation;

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

        // The button stays on while the picker is open, which is modal anyway. A button that goes off loses the keyboard focus, and
        // then the window has none when the picker closes: Esc and Enter did nothing (BHV-UI-323).
        BrowseCommand = new AsyncRelayCommand(BrowseAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
    }

    /// <summary>The text of the folder field.</summary>
    [ObservableProperty]
    public partial string Folder { get; set; } = string.Empty;

    /// <summary>What the live check says about the folder, worded; null while there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? StatusText { get; private set; }

    /// <summary>
    /// The colour role of <see cref="StatusText"/>: Ok for a usable folder, Warn for a usable one with a warning, Bad for a refused one,
    /// Mute while the check runs.
    /// </summary>
    [ObservableProperty]
    public partial BandTone StatusTone { get; private set; } = BandTone.Mute;

    /// <summary>Whether the check found that the folder typed now cannot be used. A folder that could not be checked is not refused: it may be right.</summary>
    internal bool IsRefused { get; private set; }

    /// <summary>Whether Use this folder may be pressed; the dialog's button follows it.</summary>
    public DialogButtonState UseState { get; }

    /// <summary>Opens the folder picker and puts the answer in <see cref="Folder"/>.</summary>
    public AsyncRelayCommand BrowseCommand { get; }

    /// <summary>Completed when the live check of the text typed now has been computed and handed to the UI thread, for a test to wait for.</summary>
    internal Task Settled { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Stops the check that still runs; the flow calls it when its dialog is closed. A check walks the whole folder, which can be a
    /// whole drive, and nobody waits for the answer any more.
    /// </summary>
    public void StopCheck() => _running?.Cancel();

    partial void OnFolderChanged(string value)
    {
        // Explorer's "Copy as path" puts the path in quotes, which no path can hold: the field takes the path itself.
        if (value.Trim() is ['"', .. { Length: > 0 } path, '"'])
        {
            Folder = path;
            return;
        }

        _running?.Cancel();
        int generation = ++_generation;
        if (string.IsNullOrWhiteSpace(value))
        {
            Apply(new FolderCheck(FolderCheckKind.None, string.Empty));
            Settled = Task.CompletedTask;
            return;
        }

        // Nothing is claimed about the new text until its check has answered: the button is off and the line says it is checked.
        UseState.IsEnabled = false;
        IsRefused = false;
        StatusText = Strings.State_Checking;
        StatusTone = BandTone.Mute;
        var source = new CancellationTokenSource();
        _running = source;
        Settled = Task.Run(() => CheckAsync(value, generation, source.Token));
    }

    private async Task CheckAsync(string value, int generation, CancellationToken token)
    {
        FolderCheck check;
        try
        {
            check = await _check(value, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }

        _ui.Post(() =>
        {
            if (generation == _generation)
            {
                Apply(check);
            }
        });
    }

    private void Apply(FolderCheck check)
    {
        StatusText = check.Text.Length > 0 ? check.Text : null;
        StatusTone = check.Kind switch
        {
            FolderCheckKind.Usable => BandTone.Ok,
            FolderCheckKind.UsableWithWarning => BandTone.Warn,
            FolderCheckKind.Overlap or FolderCheckKind.Invalid or FolderCheckKind.CannotCheck => BandTone.Bad,
            _ => BandTone.Mute,
        };
        IsRefused = check.Kind is FolderCheckKind.Overlap or FolderCheckKind.Invalid;
        UseState.IsEnabled = check.Kind is FolderCheckKind.Usable or FolderCheckKind.UsableWithWarning;
    }

    private async Task BrowseAsync()
    {
        string? picked = await _pick(Folder);
        if (picked is not null)
        {
            Folder = picked;
        }
    }
}
