using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// The 125 and 150 percent checks (APP-14, BHV-UI-258). A scale factor is put on the window's content, or on the root of a popup, as a
/// layout transform: the same window then has room for 1/factor of its content, which is what larger text does to it. WPF lays out in
/// device-independent units, so a higher DPI alone changes no layout and could not fail. Real Windows text scaling is the owner's check.
/// </summary>
internal static class Scaling
{
    // What layout rounding may leave over. An edge half a unit past the window is cut off.
    private const double Tolerance = 0.5;

    /// <summary>The factors every dialog is checked at.</summary>
    public static IReadOnlyList<double> Factors { get; } = [1.0, 1.25, 1.5];

    /// <summary>Scales everything the window holds, its dialogs included.</summary>
    public static void Apply(Window window, double factor)
    {
        ArgumentNullException.ThrowIfNull(window);
        ((FrameworkElement)window.Content).LayoutTransform = new ScaleTransform(factor, factor);
    }

    /// <summary>
    /// Scales a popup. A popup is a visual tree of its own and does not take the window's transform, so it is scaled by itself: give it
    /// the <see cref="ContextMenu"/> or the popup's child.
    /// </summary>
    public static void ApplyToPopup(FrameworkElement popupRoot, double factor)
    {
        ArgumentNullException.ThrowIfNull(popupRoot);
        popupRoot.LayoutTransform = new ScaleTransform(factor, factor);
    }

    /// <summary>
    /// Asserts that <paramref name="dialog"/> can be seen whole, its title and its footer with it: inside the window and not cut by a
    /// scroll area around it. Then every button inside it: a button in a scrolling part of the dialog is brought into view first, and
    /// each one has to be inside the window, the dialog and the scroll areas around it. An edge exactly on an edge is inside.
    /// </summary>
    public static void AssertFits(FrameworkElement dialog, Window window)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(window);
        AssertInView(dialog, window, "The dialog");
        foreach (ButtonBase button in Visuals.All(dialog).OfType<ButtonBase>().Where(button => button.IsVisible && !IsInside<ScrollBar>(button, dialog)))
        {
            button.BringIntoView();
            window.UpdateLayout();
            string what = $"The button '{(button as ContentControl)?.Content}'";
            AssertInView(button, window, what);
            AssertInside(BoundsIn(button, window), BoundsIn(dialog, window), what, "the dialog");
        }
    }

    /// <summary>
    /// Asserts that no text of <paramref name="root"/> is cut off sideways or by the box it was given: each one ends inside the root and
    /// none is clipped by its layout. A text that trims itself with an ellipsis is not clipped. The inside of a text box scrolls and is
    /// left out.
    /// </summary>
    public static void AssertNoTextCut(FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        foreach (TextBlock text in Visuals.All(root).OfType<TextBlock>().Where(text => text.IsVisible && !IsInside<TextBoxBase>(text, root)))
        {
            Rect bounds = text.TransformToAncestor(root).TransformBounds(new Rect(text.RenderSize));
            Assert.True(
                bounds.Left > -Tolerance && bounds.Right < root.ActualWidth + Tolerance && LayoutInformation.GetLayoutClip(text) is null,
                $"'{text.Text}' at {bounds} is cut off in a width of {root.ActualWidth}.");
        }
    }

    // The arrows and the track of a scroll bar are buttons to WPF and texts of a text box lie in a box that scrolls; neither is content of
    // the dialog.
    private static bool IsInside<T>(DependencyObject element, DependencyObject root)
    {
        for (DependencyObject? parent = VisualTreeHelper.GetParent(element); parent is not null && parent != root; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is T)
            {
                return true;
            }
        }

        return false;
    }

    private static void AssertInView(FrameworkElement element, Window window, string what)
    {
        Rect bounds = BoundsIn(element, window);
        AssertInside(bounds, new Rect(0, 0, window.ActualWidth, window.ActualHeight), what, "the window");
        for (DependencyObject? parent = VisualTreeHelper.GetParent(element); parent is not null && parent != window; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ScrollContentPresenter view)
            {
                AssertInside(bounds, BoundsIn(view, window), what, "the scroll area around it");
            }
        }
    }

    private static Rect BoundsIn(FrameworkElement element, Window window) =>
        element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize));

    private static void AssertInside(Rect inner, Rect outer, string what, string where) =>
        Assert.True(
            inner.Left > outer.Left - Tolerance && inner.Top > outer.Top - Tolerance
                && inner.Right < outer.Right + Tolerance && inner.Bottom < outer.Bottom + Tolerance,
            $"{what} at {inner} is cut off by {where} at {outer}.");
}
