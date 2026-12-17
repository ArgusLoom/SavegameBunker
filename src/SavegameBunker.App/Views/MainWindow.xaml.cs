using System.ComponentModel;
using SavegameBunker.App.Properties;
using SavegameBunker.App.ViewModels;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SavegameBunker.App.Views;

/// <summary>
/// The main window. It binds to <see cref="ShellViewModel"/> and holds no logic of its own: what is
/// enabled and what a row says come from the queue through the view models (APP-01).
/// </summary>
public sealed partial class MainWindow : FluentWindow
{
    private readonly ShellViewModel _shell;

    // Set only by the close flow when it said yes, and by a test that tears a window down.
    private bool _closeAllowed;
    private bool _forceClose;

    /// <summary>Creates the window over the view model the composition root built.</summary>
    internal MainWindow(ShellViewModel shell, DialogHost dialogs)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(dialogs);
        _shell = shell;
        DataContext = shell;
        InitializeComponent();
        dialogs.Attach(DialogHostElement);

        // Esc closes the snackbar when no dialog is open; a dialog takes Esc for itself before it reaches the window.
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape && !shell.Gate.IsDialogOpen && shell.Snackbar.IsVisible)
            {
                shell.Snackbar.Dismiss();
                e.Handled = true;
            }
        };
        Title = Strings.MainWindowTitle;

        // Name and version (UI-SPEC section 13); the taskbar title stays the bare name.
        Version version = typeof(MainWindow).Assembly.GetName().Version!;
        AppTitleBar.Title = $"{Strings.MainWindowTitle} {version.ToString(version.Build > 0 ? 3 : 2)}";

        // The window follows the Windows light or dark setting while it runs; ThemeTokens, attached at start, swaps the
        // token dictionary on each change and keeps the indigo accent, so the Windows accent is not taken over.
        Loaded += (_, _) => SystemThemeWatcher.Watch(this, WindowBackdropType.Mica, updateAccents: false);
    }

    /// <summary>
    /// Closes the window without the close flow, for a test that tears a window down while work is held. The shipped window never calls it:
    /// every close of the player goes through <see cref="OnClosing"/> (APP-06).
    /// </summary>
    internal void CloseWithoutAsking()
    {
        _forceClose = true;
        Close();
    }

    /// <inheritdoc />
    /// <remarks>
    /// The only place that decides whether the window closes. A close is held back while the flow of <see cref="CloseCoordinator"/> decides, and
    /// it is refused outright in the final step of a restore whatever asked: the flow's answer can be older than the phase (APP-06, RST-13).
    /// </remarks>
    protected override void OnClosing(CancelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnClosing(e);
        if (_forceClose)
        {
            return;
        }

        if (_closeAllowed && !_shell.Closing.IsInFinalStep)
        {
            return;
        }

        e.Cancel = true;
        _closeAllowed = false;
        if (!_shell.Closing.IsDeciding)
        {
            _ = DecideAsync();
        }
    }

    private async Task DecideAsync()
    {
        // The closing event is still running when this starts, and a window cannot be closed from inside it: continue after it has ended.
        await Task.Yield();
        bool close;
        try
        {
            close = await _shell.Closing.RunAsync();
        }
#pragma warning disable CA1031 // A question that cannot be shown must not trap the window; the final step is still never cut off.
        catch (Exception)
        {
            close = !_shell.Closing.IsInFinalStep;
        }
#pragma warning restore CA1031

        if (close && IsLoaded)
        {
            _closeAllowed = true;
            Close();
        }
    }
}
