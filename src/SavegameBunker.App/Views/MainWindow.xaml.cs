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
    /// <summary>Creates the window over the view model the composition root built.</summary>
    internal MainWindow(ShellViewModel shell, DialogHost dialogs)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(dialogs);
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
}
