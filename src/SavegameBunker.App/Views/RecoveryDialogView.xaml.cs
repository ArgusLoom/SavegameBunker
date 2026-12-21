using System.Windows.Controls;

namespace SavegameBunker.App.Views;

/// <summary>
/// The body of the recovery dialog: the sentence that the old saves are safe, the command cards and the Keep the folders link over a
/// <c>RecoveryDialogViewModel</c>. It holds no logic; the choices come from the view model and the dialog closes through its event.
/// </summary>
public sealed partial class RecoveryDialogView : UserControl
{
    /// <summary>Creates the view.</summary>
    public RecoveryDialogView() => InitializeComponent();
}
