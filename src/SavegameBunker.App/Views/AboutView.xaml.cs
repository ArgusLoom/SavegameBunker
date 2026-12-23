using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace SavegameBunker.App.Views;

/// <summary>
/// The body of the About dialog over an <c>AboutViewModel</c>. It holds no logic; the links run the view model's commands. It only
/// sees to it that the guide link's line is noticed: it announces it to a screen reader, which WPF does not do for a live region
/// alone, and scrolls to it where the dialog is too low to show it (BHV-UI-297).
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

            // Only after the layout pass does the line have a place to scroll to.
            _ = Dispatcher.BeginInvoke(line.BringIntoView, DispatcherPriority.Loaded);
        }
    }
}
