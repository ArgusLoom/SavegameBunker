using System.Diagnostics;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

/// <summary>
/// The only way <see cref="V2Driver"/> reports an operation that no Core code backs yet: the test
/// is skipped with a <c>pending:</c> reason instead of passing or failing, so an unbuilt operation
/// is never reported as working.
/// </summary>
/// <remarks>
/// The reason format must match the skip gate's regex <c>^pending: slice=(\w+) op=\w+$</c>
/// (scripts/check-test-skips.ps1), so <c>operation</c> is a <c>nameof(...)</c> of the driver
/// member: no dots, no spaces. The gate accepts a pending skip only in a class ending
/// <c>_V2</c> and only for a slice listed in scripts/skip-allowance.json, which shrinks as the
/// slices get built. Each later phase turns its slice's pending skips into live tests.
/// </remarks>
internal static class Pending
{
    /// <summary>Skips the running test as pending; never returns a value.</summary>
    public static T Op<T>(Slice slice, string operation)
    {
        Op(slice, operation);
        throw new UnreachableException();
    }

    /// <summary>Skips the running test as pending.</summary>
    public static void Op(Slice slice, string operation)
    {
        Assert.Skip($"pending: slice={slice} op={operation}");
    }
}
