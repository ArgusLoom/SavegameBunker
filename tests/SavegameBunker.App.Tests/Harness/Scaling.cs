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
    /// Asserts that an open popup, a <see cref="ContextMenu"/> or the child of a <see cref="Popup"/>, lies on the screen, a menu
    /// also clear of the taskbar, and that every item of the menu, or every row of the list, can be seen whole in it: brought into view where the popup scrolls,
    /// then inside the popup's own window, its scroll areas and that room. No text of an item is clipped, and the header of a menu
    /// item is as wide as its words need. A row of a list may trim its texts with an ellipsis, a menu item may not.
    /// </summary>
    public static void AssertPopupFits(FrameworkElement popupRoot)
    {
        ArgumentNullException.ThrowIfNull(popupRoot);
        PresentationSource source = PresentationSource.FromVisual(popupRoot);
        Assert.True(source is not null, "The popup is not open.");
        var surface = (FrameworkElement)source.RootVisual;

        // WPF keeps a menu off the taskbar; any other popup is on top of everything and may lie over it, as the list of a combo box does.
        (Rect room, string where) = popupRoot is ContextMenu
            ? (SystemParameters.WorkArea, "the work area")
            : (new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight), "the screen");
        AssertInside(OnScreen(popupRoot, source), room, "The popup", where);

        Control[] items = popupRoot is ContextMenu menu
            ? [.. menu.Items.OfType<MenuItem>().Where(item => item.IsVisible)]
            : [.. Visuals.All(popupRoot).OfType<ListBoxItem>().Where(item => item.IsVisible)];
        Assert.True(items.Length > 0, "The popup shows nothing to look at.");
        foreach (Control item in items)
        {
            item.BringIntoView();
            popupRoot.UpdateLayout();
            string what = item is MenuItem { Header: string header } ? $"The item '{header}'" : "A row";
            Rect bounds = item.TransformToAncestor(surface).TransformBounds(new Rect(item.RenderSize));
            AssertInside(bounds, new Rect(surface.RenderSize), what, "the popup's window");
            for (DependencyObject? parent = VisualTreeHelper.GetParent(item); parent is not null; parent = VisualTreeHelper.GetParent(parent))
            {
                if (parent is ScrollContentPresenter view)
                {
                    AssertInside(bounds, view.TransformToAncestor(surface).TransformBounds(new Rect(view.RenderSize)), what, "the scroll area around it");
                }
            }

            AssertInside(OnScreen(item, source), room, what, where);
            foreach (TextBlock text in Visuals.All(item).OfType<TextBlock>().Where(text => text.IsVisible && text.Text.Length > 0))
            {
                Assert.True(LayoutInformation.GetLayoutClip(text) is null, $"'{text.Text}' is clipped.");
                if (item is MenuItem)
                {
                    var free = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
                    TextOptions.SetTextFormattingMode(free, TextOptions.GetTextFormattingMode(text));
                    free.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Assert.True(text.ActualWidth > free.DesiredSize.Width - Tolerance, $"'{text.Text}' has {text.ActualWidth} of the {free.DesiredSize.Width} it needs.");
                }
            }
        }
    }

    // Where an element of a popup lies on the screen, in the units of the work area.
    private static Rect OnScreen(FrameworkElement element, PresentationSource source)
    {
        Matrix fromDevice = source.CompositionTarget.TransformFromDevice;
        return new Rect(
            fromDevice.Transform(element.PointToScreen(default)),
            fromDevice.Transform(element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight))));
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
