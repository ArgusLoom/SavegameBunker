using System.Windows;
using SavegameBunker.Core.Settings;

namespace SavegameBunker.App.Views;

/// <summary>
/// Decides where the main window opens from where it was left and from the screen (APP-09, UI-SPEC section 12.1). It is a pure
/// function so every case is a number in and a number out; <see cref="MainWindow"/> is its only caller.
/// </summary>
internal static class WindowPlacer
{
    // The strip at the top a window is dragged by. When less than this of it shows on one screen, the window cannot be moved any more.
    private const double TitleBarHeight = 40;
    private const double MinVisibleWidth = 100;
    private const double MinVisibleHeight = 20;

    /// <summary>
    /// The placement to apply: the saved one when it is still on a screen and fits it, else the default size centred on the primary
    /// screen, never smaller than <paramref name="minimum"/> and never larger than the primary screen. A saved size below
    /// <paramref name="minimum"/> becomes the minimum. A maximized window stays maximized whatever happens to its normal bounds.
    /// </summary>
    /// <param name="saved">The place the window was left at, or null.</param>
    /// <param name="screens">Each screen, in device-independent units. The rectangle around all of them can hold corners no screen shows.</param>
    /// <param name="primary">The work area of the primary screen.</param>
    /// <param name="minimum">The smallest size of the window.</param>
    /// <param name="normal">The size the window has without a saved place.</param>
    public static WindowPlacement Place(WindowPlacement? saved, IReadOnlyList<Rect> screens, Rect primary, Size minimum, Size normal)
    {
        ArgumentNullException.ThrowIfNull(screens);
        WindowPlacement fallback = Default(primary, minimum, normal);
        if (saved is null)
        {
            return fallback;
        }

        double width = Math.Max(saved.Width, minimum.Width);
        double height = Math.Max(saved.Height, minimum.Height);
        Rect all = screens.Aggregate(Rect.Empty, Rect.Union);
        if (all.IsEmpty || width > all.Width || height > all.Height)
        {
            return fallback with { Maximized = saved.Maximized };
        }

        var titleBar = new Rect(saved.Left, saved.Top, width, TitleBarHeight);
        if (!screens.Select(screen => Rect.Intersect(titleBar, screen)).Any(visible => !visible.IsEmpty && visible.Width >= MinVisibleWidth && visible.Height >= MinVisibleHeight))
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
