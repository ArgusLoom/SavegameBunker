// Exempt file: the editorconfig sets the banned-API rule to none for this one path, so File.Delete compiles here.
namespace Fixture;

internal static class PhysicalFileOperations
{
    internal static void Run()
    {
        File.Delete("a.txt");
    }
}
