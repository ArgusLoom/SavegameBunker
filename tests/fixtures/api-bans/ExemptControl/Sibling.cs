// Sibling in the same folder: not exempt, so the same call must fail here. Expected violation: line 8.
namespace Fixture;

internal static class Sibling
{
    internal static void Run()
    {
        File.Delete("a.txt");
    }
}
