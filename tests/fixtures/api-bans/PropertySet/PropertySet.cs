// Category: property write, banned by the P: ID. Expected violation: line 9, LastWriteTimeUtc.
namespace Fixture;

internal static class PropertySet
{
    internal static void Run(FileInfo info)
    {
        // The next line is the one the ban must flag.
        info.LastWriteTimeUtc = DateTime.UnixEpoch;
    }
}
