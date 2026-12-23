using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;

namespace SavegameBunker.App.Views;

/// <summary>
/// The body of the About dialog over an <c>AboutViewModel</c>. It holds no logic; the links run the view model's commands. The one
/// thing it does itself is to announce the guide link's line to a screen reader, which WPF does not do for a live region alone.
/// </summary>
public sealed partial class AboutView : UserControl
{
    /// <summary>Creates the view.</summary>
    public AboutView() => InitializeComponent();

    private void OnGuideStatusShown(object? sender, DataTransferEventArgs e)
    {
        if (sender is TextBlock { Text.Length: > 0 } line)
        {
            UIElementAutomationPeer.CreatePeerForElement(line).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
