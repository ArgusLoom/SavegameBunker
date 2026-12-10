// Category: namespace ban. Expected violation: line 9, Dispatcher.
namespace Fixture;

internal static class NamespaceBan
{
    internal static bool Run()
    {
        // The next line is the one the ban must flag.
        return System.Windows.Threading.Dispatcher.CurrentDispatcher is null;
    }
}
