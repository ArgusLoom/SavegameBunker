using System.Windows.Controls;

namespace SavegameBunker.App.Views;

/// <summary>The verdict band over <c>VerdictBandViewModel</c>; it has no logic of its own (UI-SPEC section 4).</summary>
public sealed partial class VerdictBandView : UserControl
{
    /// <summary>Creates the band.</summary>
    public VerdictBandView() => InitializeComponent();
}
