using SavegameBunker.App.Formatting;

namespace SavegameBunker.App.Tests;

/// <summary>
/// <see cref="SizeFormat"/> is a one-method class; its own small test file keeps the v1.0.2 case
/// (which lived beside the id-slug tests there) next to the other formatter tests.
/// </summary>
public sealed class SizeFormatTests
{
    [Theory]
    [InlineData(0, "0.0 KB")]
    [InlineData(500, "0.5 KB")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(3_250_586, "3.1 MB")]
    [InlineData(1024L * 1024, "1.0 MB")]
    [InlineData(1024L * 1024 * 1024, "1.0 GB")]
    public void Describes_bytes_in_the_appropriate_unit_to_one_decimal_place(long bytes, string expected)
    {
        Assert.Equal(expected, SizeFormat.Describe(bytes));
    }
}
