using System.Globalization;
using System.Text;
using SavegameBunker.App.Properties;

namespace SavegameBunker.App.Formatting;

/// <summary>
/// The one byte-count-to-human-readable rule and the one count rule (UI-SPEC section 12.3, G5), shared by
/// every size and count on screen so two surfaces describe a given total identically.
/// </summary>
internal static class SizeFormat
{
    private const double Step = 1024;

    /// <summary>
    /// KB below 1 MB, MB below 1 GB, GB below 1 TB and TB from there: one decimal below 10 ("4.7 MB"), none from
    /// 10 up ("640 MB"), rounded away from zero. A value that rounds up to 1024 of a unit is reported in the
    /// next one, so 1,048,575 bytes reads "1.0 MB", not "1024 KB", and a file of a few bytes reads "0.1 KB". The decimal separator is the one of
    /// <paramref name="culture"/>; the unit texts come from <c>Strings.resx</c>.
    /// </summary>
    /// <param name="bytes">The size.</param>
    /// <param name="culture">The caller's culture; a size does not change with the machine's locale unless the caller says so.</param>
    internal static string Describe(long bytes, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        // The unit is chosen as a number, not by comparing unit texts, so two units that share a text in
        // some translation cannot pick the wrong branch (re-review IN-02).
        int unit = 0;
        double value = bytes / Step;
        while (unit < 3 && Math.Round(value, MidpointRounding.AwayFromZero) >= Step)
        {
            value /= Step;
            unit++;
        }

        // A few bytes are not nothing: only 0 reads "0.0 KB".
        double oneDecimal = Math.Max(Math.Round(value, 1, MidpointRounding.AwayFromZero), bytes > 0 ? 0.1 : 0);
        string number = oneDecimal < 10
            ? oneDecimal.ToString("0.0", culture)
            : Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", culture);

        string template = unit switch
        {
            0 => Strings.Size_Kilobytes,
            1 => Strings.Size_Megabytes,
            2 => Strings.Size_Gigabytes,
            _ => Strings.Size_Terabytes,
        };
        return string.Format(culture, CompositeFormat.Parse(template), number);
    }

    /// <summary>A count with the thousands separator of <paramref name="culture"/>: "1,234" or "1.234".</summary>
    internal static string Count(long count, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return count.ToString("N0", culture);
    }
}
