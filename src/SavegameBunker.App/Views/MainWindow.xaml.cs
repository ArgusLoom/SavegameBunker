using System.ComponentModel;
using System.Windows;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Settings;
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

    /// <summary>What a drag over the window may do; the overlay shows it.</summary>
    internal DropTarget DropTarget { get; }

    /// <summary>Creates the window over the view model the composition root built.</summary>
    internal MainWindow(ShellViewModel shell, DialogHost dialogs)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(dialogs);
        _shell = shell;
        DataContext = shell;
        InitializeComponent();
        dialogs.Attach(DialogHostElement);
        DropTarget = new DropTarget(shell.AddGame.Command, WpfDispatcher.ForCurrentThread());
        DropOverlay.DataContext = DropTarget;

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

        // Where and how large the window was left, decided before it is shown (APP-09). A window without settings keeps the place and
        // the size of its XAML.
        if (shell.Settings is { } settings)
        {
            ApplyPlacement(settings.Window);
        }

        // Name and version (UI-SPEC section 13); the taskbar title stays the bare name.
        Version version = typeof(MainWindow).Assembly.GetName().Version!;
        AppTitleBar.Title = $"{Strings.MainWindowTitle} {AboutViewModel.VersionText(version)}";

        // The window follows the Windows light or dark setting while it runs; ThemeTokens, attached at start, swaps the
        // token dictionary on each change and keeps the indigo accent, so the Windows accent is not taken over.
        Loaded += (_, _) => SystemThemeWatcher.Watch(this, WindowBackdropType.Mica, updateAccents: false);

        // The theme chosen in the Settings menu, for this run only.
        shell.Theme.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ThemeSwitcher.Choice))
            {
                ThemeApplier.Apply(this, shell.Theme.Choice);
            }
        };
    }

    /// <summary>
    /// Asks the window to tell the log, at its first rendered frame, how long it took since <paramref name="startedAt"/>: the one figure the
    /// owner reads against the 1-second target (APP-11). Call it before the window is shown.
    /// </summary>
    /// <param name="startedAt">The <see cref="TimeProvider.GetTimestamp"/> value taken at the first line of the start.</param>
    internal void NoteStart(long startedAt)
    {
        void OnRendered(object? sender, EventArgs e)
        {
            ContentRendered -= OnRendered;
            _shell.NoteWindowUsable(startedAt);
        }

        ContentRendered += OnRendered;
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

    // A save folder dragged onto the window (APP-13). The window answers on the way down (the Preview events), because a text box
    // takes drags itself and would swallow them. Handled and Effects are both needed, or WPF never raises Drop.

    /// <inheritdoc />
    protected override void OnPreviewDragEnter(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        _ = DropTarget.EnterAsync(DropTarget.PathsOf(e.Data));
        Answer(e);
    }

    /// <inheritdoc />
    protected override void OnPreviewDragOver(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        DropTarget.Over();
        Answer(e);
    }

    /// <inheritdoc />
    protected override void OnPreviewDragLeave(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        DropTarget.Leave();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnPreviewDrop(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        Answer(e);
        _ = DropTarget.DropAsync(DropTarget.PathsOf(e.Data));
    }

    // The cursor of the drag: copy when a drop would be taken, else no-drop.
    private void Answer(DragEventArgs e)
    {
        e.Effects = DropTarget.Accepts ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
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
            _shell.NoteClosing(CurrentPlacement());
            return;
        }

        e.Cancel = true;
        _closeAllowed = false;
        if (!_shell.Closing.IsDeciding)
        {
            _ = DecideAsync();
        }
    }

    private void ApplyPlacement(WindowPlacement? saved)
    {
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        WindowPlacement placed = WindowPlacer.Place(saved, Screens.InUnitsOf(screen), SystemParameters.WorkArea, new Size(MinWidth, MinHeight), new Size(Width, Height));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = placed.Left;
        Top = placed.Top;
        Width = placed.Width;
        Height = placed.Height;
        if (placed.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    // The restored bounds are the bounds a maximized window returns to, so the same four numbers serve both states.
    private WindowPlacement? CurrentPlacement()
    {
        Rect bounds = RestoreBounds;
        return bounds.IsEmpty || !double.IsFinite(bounds.Left) || !double.IsFinite(bounds.Top) || !double.IsFinite(bounds.Width) || !double.IsFinite(bounds.Height)
            ? null
            : new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized);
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
