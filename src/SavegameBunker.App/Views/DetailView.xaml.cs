using System.Windows.Controls;

namespace SavegameBunker.App.Views;

/// <summary>The detail pane over <c>DetailViewModel</c>; it has no logic of its own (UI-SPEC section 6).</summary>
public sealed partial class DetailView : UserControl
{
    /// <summary>Creates the pane.</summary>
    public DetailView() => InitializeComponent();
}
