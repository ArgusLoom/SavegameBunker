using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace SavegameBunker.App.Views;

/// <summary>The status bar over <c>StatusBarViewModel</c>; Settings opens its menu (UI-SPEC section 7).</summary>
public sealed partial class StatusBarView : UserControl
{
    /// <summary>Creates the bar.</summary>
    public StatusBarView() => InitializeComponent();

    // Settings opens its menu above itself, with the button as the placement target. A right click is the framework's: it
    // takes the same place from ContextMenuService.Placement in the XAML.
    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var button = (FrameworkElement)sender;
        if (button.ContextMenu is { } menu)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Top;
            menu.IsOpen = true;
        }
    }
}
