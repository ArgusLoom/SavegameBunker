// Category: constructor taking a path. Expected violation: line 9, StreamWriter.
namespace Fixture;

internal static class Constructor
{
    internal static void Run()
    {
        // The next line is the one the ban must flag.
        using StreamWriter writer = new StreamWriter("a.txt");
    }
}
