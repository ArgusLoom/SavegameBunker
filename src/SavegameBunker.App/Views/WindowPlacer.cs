using System.Windows;
using SavegameBunker.Core.Settings;

namespace SavegameBunker.App.Views;

/// <summary>
/// Decides where the main window opens from where it was left and from the screen (APP-09, UI-SPEC section 12.1). It is a pure
/// function so every case is a number in and a number out; <see cref="MainWindow"/> is its only caller.
/// </summary>
internal static class WindowPlacer
{
    // A window of which less than this shows on a screen cannot be reached any more: its title bar is gone.
    private const double MinVisibleWidth = 100;
    private const double MinVisibleHeight = 40;

    /// <summary>
    /// The placement to apply: the saved one when it is still on a screen and fits it, else the default size centred on the primary
    /// screen, never smaller than <paramref name="minimum"/> and never larger than the primary screen. A saved size below
    /// <paramref name="minimum"/> becomes the minimum. A maximized window stays maximized whatever happens to its normal bounds.
    /// </summary>
    /// <param name="saved">The place the window was left at, or null.</param>
    /// <param name="screen">Every screen together (the virtual screen), in device-independent units.</param>
    /// <param name="primary">The work area of the primary screen.</param>
    /// <param name="minimum">The smallest size of the window.</param>
    /// <param name="normal">The size the window has without a saved place.</param>
    public static WindowPlacement Place(WindowPlacement? saved, Rect screen, Rect primary, Size minimum, Size normal)
    {
        WindowPlacement fallback = Default(primary, minimum, normal);
        if (saved is null)
        {
            return fallback;
        }

        double width = Math.Max(saved.Width, minimum.Width);
        double height = Math.Max(saved.Height, minimum.Height);
        if (width > screen.Width || height > screen.Height)
        {
            return fallback with { Maximized = saved.Maximized };
        }

        Rect visible = Rect.Intersect(new Rect(saved.Left, saved.Top, width, height), screen);
        if (visible.IsEmpty || visible.Width < MinVisibleWidth || visible.Height < MinVisibleHeight)
        {
            return fallback with { Maximized = saved.Maximized };
        }

        return new WindowPlacement(saved.Left, saved.Top, width, height, saved.Maximized);
    }

    private static WindowPlacement Default(Rect primary, Size minimum, Size normal)
    {
        double width = Math.Max(minimum.Width, Math.Min(normal.Width, primary.Width));
        double height = Math.Max(minimum.Height, Math.Min(normal.Height, primary.Height));
        return new WindowPlacement(
            primary.Left + ((primary.Width - width) / 2),
            primary.Top + ((primary.Height - height) / 2),
            width,
            height,
            false);
    }
}
