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
    internal MainWindow(ShellViewModel shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        DataContext = shell;
        InitializeComponent();
        Title = Strings.MainWindowTitle;

        // The window follows the Windows light or dark setting while it runs; ThemeTokens, attached at start, swaps the
        // token dictionary on each change and keeps the indigo accent, so the Windows accent is not taken over.
        Loaded += (_, _) => SystemThemeWatcher.Watch(this, WindowBackdropType.Mica, updateAccents: false);
    }
}
