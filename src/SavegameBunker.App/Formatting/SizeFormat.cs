using System.Globalization;
using System.Text;
using SavegameBunker.App.Properties;

namespace SavegameBunker.App.Formatting;

/// <summary>
/// The one byte-count-to-human-readable rule, shared by the Add Game dialog's resolve-and-report
/// line and the main window's Size column so both describe a given byte total identically.
/// </summary>
internal static class SizeFormat
{
    private const long Kb = 1024;
    private const long Mb = Kb * 1024;
    private const long Gb = Mb * 1024;
    private static readonly long[] Divisors = [Kb, Mb, Gb];

    /// <summary>
    /// Below 1 MB reports KB, below 1 GB reports MB, at or above 1 GB reports GB: always one decimal
    /// place, rounded away from zero, formatted with the invariant culture so the reported size does
    /// not change with the machine's locale. A value that rounds up to 1024 of a unit is reported in the
    /// next one, so 1,048,575 bytes reads "1.0 MB", not "1024.0 KB". The unit texts come from
    /// <c>Strings.resx</c>.
    /// </summary>
    internal static string Describe(long bytes)
    {
        // The unit is chosen as a number, not by comparing unit texts, so two units that share a text in
        // some translation cannot pick the wrong branch (re-review IN-02).
        int unit = bytes >= Gb ? 2 : bytes >= Mb ? 1 : 0;
        double rounded = Math.Round(bytes / (double)Divisors[unit], 1, MidpointRounding.AwayFromZero);
        if (rounded >= Kb && unit < 2)
        {
            unit++;
            rounded = 1.0;
        }

        string template = unit switch
        {
            0 => Strings.Size_Kilobytes,
            1 => Strings.Size_Megabytes,
            _ => Strings.Size_Gigabytes,
        };
        return string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse(template), rounded.ToString("0.0", CultureInfo.InvariantCulture));
    }
}
