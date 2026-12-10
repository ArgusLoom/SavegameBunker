// Category: method group conversion. Expected violation: line 9, File.Delete.
namespace Fixture;

internal static class MethodGroup
{
    internal static Action<string> Run()
    {
        // The next line is the one the ban must flag.
        Action<string> action = File.Delete;
        return action;
    }
}
