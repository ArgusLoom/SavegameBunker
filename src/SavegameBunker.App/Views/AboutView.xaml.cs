using System.Windows.Controls;

namespace SavegameBunker.App.Views;

/// <summary>The body of the About dialog over an <c>AboutViewModel</c>. It holds no logic; the link runs the view model's command.</summary>
public sealed partial class AboutView : UserControl
{
    /// <summary>Creates the view.</summary>
    public AboutView() => InitializeComponent();
}
