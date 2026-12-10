// Category: type ban at a use site (typeof). Expected violation: line 9, FileStream.
namespace Fixture;
// Measured: a T: entry flags typeof and construction, not locals, fields or parameters of the type.
internal static class TypeBan
{
    internal static Type Run()
    {
        // The next line is the one the ban must flag.
        return typeof(FileStream);
    }
}
