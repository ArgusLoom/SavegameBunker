using System.Windows;
using SavegameBunker.App.ViewModels;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// Puts the theme the player chose onto the window (UI-SPEC section 7). A fixed theme stops the watcher of the window, so a change of
/// the Windows setting does not take it back; following Windows starts it again. <see cref="ThemeTokens"/> hears every change the
/// library makes, so the tokens and the accent come with it. Nothing is stored (D-01).
/// </summary>
internal static class ThemeApplier
{
    /// <summary>Applies <paramref name="choice"/> to <paramref name="window"/>, which must have been loaded.</summary>
    public static void Apply(Window window, ThemeChoice choice)
    {
        ArgumentNullException.ThrowIfNull(window);

        // Also before Watch: the library adds another hook each time it is asked to watch, and one is enough.
        SystemThemeWatcher.UnWatch(window);
        if (choice == ThemeChoice.FollowWindows)
        {
            SystemThemeWatcher.Watch(window, WindowBackdropType.Mica, updateAccents: false);

            // Watch applies the Windows setting only for the first window it ever watches.
            ApplicationThemeManager.ApplySystemTheme(updateAccent: false);
            Repaint(window);
            return;
        }

        ApplicationTheme theme = choice == ThemeChoice.Light ? ApplicationTheme.Light : ApplicationTheme.Dark;

        // The theme that is already there is not painted again: the window would flicker for nothing.
        if (ApplicationThemeManager.GetAppTheme() != theme)
        {
            ApplicationThemeManager.Apply(theme, WindowBackdropType.Mica, updateAccent: false);
            Repaint(window);
        }
    }

    // A theme change puts the opaque background of the window's style back. The library takes it away again only for the window the
    // application calls its main one, so the backdrop and the title bar of this window are set here, whichever window that is.
    private static void Repaint(Window window) =>
        WindowBackgroundManager.UpdateBackground(window, ApplicationThemeManager.GetAppTheme(), WindowBackdropType.Mica);
}
