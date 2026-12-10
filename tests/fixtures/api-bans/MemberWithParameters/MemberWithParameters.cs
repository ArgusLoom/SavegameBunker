// Category: member with parameters. Expected violation: line 9, File.Delete(string).
namespace Fixture;

internal static class MemberWithParameters
{
    internal static void Run()
    {
        // The next line is the one the ban must flag.
        File.Delete("a.txt");
    }
}
