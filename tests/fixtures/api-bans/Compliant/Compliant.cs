// Compliant control: only a read-only File member, so no ban applies.
namespace Fixture;

internal static class Compliant
{
    internal static bool Run() => File.Exists("a.txt");
}
