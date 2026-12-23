using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace SavegameBunker.App.Views;

/// <summary>The detail pane over <c>DetailViewModel</c>; it has no logic of its own (UI-SPEC section 6).</summary>
public sealed partial class DetailView : UserControl
{
    /// <summary>Creates the pane.</summary>
    public DetailView() => InitializeComponent();

    // The more-actions button opens the game menu below itself, with the button as the placement target. A right click is the
    // framework's: it takes the same place from ContextMenuService.Placement in the XAML.
    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        var button = (FrameworkElement)sender;
        if (button.ContextMenu is { } menu)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }
}
