// Category: property read. Expected violation: line 9, DateTime.Now.
namespace Fixture;

internal static class PropertyGet
{
    internal static DateTime Run()
    {
        // The next line is the one the ban must flag.
        return DateTime.Now;
    }
}
