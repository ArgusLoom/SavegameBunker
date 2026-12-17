using System.Windows.Controls;

namespace SavegameBunker.App.Views;

/// <summary>The status bar over <c>StatusBarViewModel</c>; the Settings menu is added with its commands (UI-SPEC section 7).</summary>
public sealed partial class StatusBarView : UserControl
{
    /// <summary>Creates the bar.</summary>
    public StatusBarView() => InitializeComponent();
}
