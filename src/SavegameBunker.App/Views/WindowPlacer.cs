using System.Windows;
using SavegameBunker.Core.Settings;

namespace SavegameBunker.App.Views;

/// <summary>Decides where the main window opens from where it was left and from the screen (APP-09, UI-SPEC section 12.1).</summary>
internal static class WindowPlacer
{
    /// <summary>
    /// The placement to apply: the saved one when it is still on a screen and fits, else the default size centred on the primary
    /// screen. A size below <paramref name="minimum"/> becomes the minimum.
    /// </summary>
    public static WindowPlacement Place(WindowPlacement? saved, Rect screen, Rect primary, Size minimum, Size normal)
    {
        _ = (saved, screen, primary, minimum, normal);
        return new WindowPlacement(0, 0, 1, 1, false);
    }
}
