using System.Globalization;
using SavegameBunker.App.Formatting;

namespace SavegameBunker.App.Tests;

/// <summary>
/// UI-SPEC section 12.3 (G5): KB, MB, GB and TB, one decimal below 10 and none from 10 up, with the
/// decimal separator and the thousands separator of the culture the caller passes.
/// </summary>
public sealed class SizeFormatTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo DeDe = CultureInfo.GetCultureInfo("de-DE");

    [Theory]
    [Trait("Behavior", "BHV-UI-112")]
    [InlineData(0, "0.0 KB")]
    [InlineData(1, "0.1 KB")]
    [InlineData(51, "0.1 KB")]
    [InlineData(500, "0.5 KB")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(10 * 1024, "10 KB")]
    [InlineData(3_250_586, "3.1 MB")]
    [InlineData(10_422_845, "9.9 MB")]
    [InlineData(10_443_817, "10 MB")]
    [InlineData(10_905_190, "10 MB")]
    [InlineData(1024L * 1024, "1.0 MB")]
    [InlineData(640L * 1024 * 1024, "640 MB")]
    [InlineData(1024L * 1024 * 1024, "1.0 GB")]
    [InlineData(1_048_575, "1.0 MB")]
    [InlineData(1_048_524, "1.0 MB")]
    [InlineData(1_073_741_823, "1.0 GB")]
    [InlineData(1_209_462_790_554, "1.1 TB")]
    [InlineData(1024L * 1024 * 1024 * 1024, "1.0 TB")]
    [InlineData(25L * 1024 * 1024 * 1024 * 1024, "25 TB")]
    public void Describes_bytes_in_the_appropriate_unit_with_one_decimal_below_ten_and_none_above(long bytes, string expected)
    {
        Assert.Equal(expected, SizeFormat.Describe(bytes, EnUs));
    }

    [Theory]
    [Trait("Behavior", "BHV-UI-112")]
    [InlineData(3_250_586, "3,1 MB")]
    [InlineData(500, "0,5 KB")]
    [InlineData(640L * 1024 * 1024, "640 MB")]
    public void The_decimal_separator_is_the_one_of_the_culture(long bytes, string expected)
    {
        Assert.Equal(expected, SizeFormat.Describe(bytes, DeDe));
    }

    [Theory]
    [Trait("Behavior", "BHV-UI-112")]
    [InlineData(0, "0", "0")]
    [InlineData(999, "999", "999")]
    [InlineData(1234, "1,234", "1.234")]
    [InlineData(1_234_567, "1,234,567", "1.234.567")]
    public void Counts_use_the_thousands_separator_of_the_culture(long count, string enUs, string deDe)
    {
        Assert.Equal(enUs, SizeFormat.Count(count, EnUs));
        Assert.Equal(deDe, SizeFormat.Count(count, DeDe));
    }
}
