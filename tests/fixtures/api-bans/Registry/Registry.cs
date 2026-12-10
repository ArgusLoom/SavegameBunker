// Category: registry type. Expected violation: line 9, Registry.
namespace Fixture;

[System.Runtime.Versioning.SupportedOSPlatform("windows")] internal static class Registry
{
    internal static bool Run()
    {
        // The next line is the one the ban must flag.
        return Microsoft.Win32.Registry.CurrentUser is null;
    }
}
