// Category: Core environment read. Expected violation: line 9, Environment.GetFolderPath.
namespace Fixture;

internal static class CoreEnvironment
{
    internal static string Run()
    {
        // The next line is the one the ban must flag.
        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }
}
