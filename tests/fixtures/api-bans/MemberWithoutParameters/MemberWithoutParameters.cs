// Category: member without parameters. Expected violation: line 9, Path.GetTempFileName.
namespace Fixture;

internal static class MemberWithoutParameters
{
    internal static string Run()
    {
        // The next line is the one the ban must flag.
        return Path.GetTempFileName();
    }
}
