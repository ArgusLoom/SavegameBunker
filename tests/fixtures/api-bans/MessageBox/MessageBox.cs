// Category: App UI type. Expected violation: line 9, MessageBox.
namespace Fixture;

internal static class MessageBox
{
    internal static void Run()
    {
        // The next line is the one the ban must flag.
        _ = System.Windows.MessageBox.Show("a");
    }
}
