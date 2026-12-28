using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Views;

/// <summary>
/// What a drag over the window may do (APP-13, UI-SPEC section 5): one existing folder, while Add game could start, is shown the overlay
/// and opens Add a game when dropped. The folder is looked at on the thread pool, because it can be on a network share, and nothing is
/// accepted before the answer is there. Every member except <see cref="PathsOf"/> belongs to the UI thread.
/// </summary>
internal sealed partial class DropTarget : ObservableObject
{
    private readonly ICommand _add;
    private readonly IUiDispatcher _ui;
    private readonly Func<string[]?, string?> _check;

    // The files of the drag that is over the window, null when none is, and the folder the check found in them.
    private string[]? _paths;
    private string? _folder;

    // Counts the drags: an answer for an earlier one is not taken.
    private int _drag;
    private bool _leaving;

    /// <summary>Creates the target over the command of Add game.</summary>
    /// <param name="add">Opens Add a game with the folder given as its parameter.</param>
    /// <param name="ui">The way back to the UI thread.</param>
    /// <param name="check">The folder a payload names, or null; a test gives its own to hold the answer back.</param>
    public DropTarget(ICommand add, IUiDispatcher ui, Func<string[]?, string?>? check = null)
    {
        ArgumentNullException.ThrowIfNull(add);
        ArgumentNullException.ThrowIfNull(ui);
        _add = add;
        _ui = ui;
        _check = check ?? (paths => DropFolder.TrySingleExistingDirectory(paths, out string folder) ? folder : null);
    }

    /// <summary>True when a drop now would be taken: the pointer gets the copy cursor then, otherwise the no-drop cursor.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverlayShown))]
    public partial bool Accepts { get; private set; }

    /// <summary>The overlay shows for a payload that would be taken and for no other.</summary>
    public bool IsOverlayShown => Accepts;

    /// <summary>The folder the overlay is about, empty while there is no overlay.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownPath))]
    public partial string OverlayPath { get; private set; } = string.Empty;

    /// <summary>The folder as the card shows it, cut at its front.</summary>
    public string ShownPath => StatusBarViewModel.CutAtFront(OverlayPath);

    /// <summary>The files of a drag payload, or null when it has none or does not hand them over.</summary>
    public static string[]? PathsOf(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        try
        {
            return data.GetDataPresent(DataFormats.FileDrop) ? data.GetData(DataFormats.FileDrop) as string[] : null;
        }
        catch (ExternalException)
        {
            // The program the drag comes from did not hand the data over.
            return null;
        }
    }

    /// <summary>
    /// The pointer came over the window, or over another part of it, with <paramref name="paths"/>. The same files as before the last
    /// <see cref="Leave"/> are the same drag and are not checked again.
    /// </summary>
    public Task EnterAsync(string[]? paths)
    {
        _leaving = false;
        if (paths is not null && _paths is not null && paths.SequenceEqual(_paths, StringComparer.Ordinal))
        {
            Show();
            return Task.CompletedTask;
        }

        End();
        _paths = paths;
        return CheckAsync(paths, _drag);
    }

    /// <summary>The pointer moved: whether Add game could start is read again.</summary>
    public void Over()
    {
        _leaving = false;
        Show();
    }

    /// <summary>
    /// The pointer left a part of the window. WPF says this also when it only moved on to the next part, followed at once by an Enter, so
    /// the drag ends one turn of the UI thread later, unless that Enter came.
    /// </summary>
    public void Leave()
    {
        _leaving = true;
        _ui.Post(() =>
        {
            if (_leaving)
            {
                End();
            }
        });
    }

    /// <summary>Takes a drop: the overlay goes, the folder is checked once more and Add a game opens with it, if it still may.</summary>
    public async Task DropAsync(string[]? paths)
    {
        End();
        string? folder = await Task.Run(() => _check(paths)).ConfigureAwait(false);
        _ui.Post(() =>
        {
            if (folder is not null && _add.CanExecute(folder))
            {
                _add.Execute(folder);
            }
        });
    }

    private async Task CheckAsync(string[]? paths, int drag)
    {
        string? folder = await Task.Run(() => _check(paths)).ConfigureAwait(false);
        _ui.Post(() =>
        {
            if (drag == _drag)
            {
                _folder = folder;
                Show();
            }
        });
    }

    private void Show()
    {
        bool accepts = !_leaving && _folder is not null && _add.CanExecute(_folder);
        OverlayPath = accepts ? _folder! : string.Empty;
        Accepts = accepts;
    }

    private void End()
    {
        _drag++;
        _paths = null;
        _folder = null;
        _leaving = false;
        Show();
    }
}
