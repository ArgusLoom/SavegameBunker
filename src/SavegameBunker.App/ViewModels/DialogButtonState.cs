using CommunityToolkit.Mvvm.ComponentModel;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Whether a dialog button may be pressed, for a dialog whose content decides it (the first-backup dialog's Use this folder).
/// The template binds the button's enabled state to it, and Enter does not press a default button that is off.
/// </summary>
internal sealed partial class DialogButtonState : ObservableObject
{
    /// <summary>True when the button may be pressed.</summary>
    [ObservableProperty]
    public partial bool IsEnabled { get; set; } = true;

    /// <summary>The label of the button while the content words it (Add 3 games), or null for the label of the request.</summary>
    [ObservableProperty]
    public partial string? Text { get; set; }
}
