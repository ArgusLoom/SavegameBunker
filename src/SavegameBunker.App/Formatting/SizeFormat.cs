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

    /// <summary>
    /// Below 1 MB reports KB, below 1 GB reports MB, at or above 1 GB reports GB: always one decimal
    /// place, rounded away from zero, formatted with the invariant culture so the reported size does
    /// not change with the machine's locale. A value that rounds up to 1024 of a unit is reported in the
    /// next one, so 1,048,575 bytes reads "1.0 MB", not "1024.0 KB". The unit texts come from
    /// <c>Strings.resx</c>.
    /// </summary>
    internal static string Describe(long bytes)
    {
        (double value, string template) = bytes switch
        {
            >= Gb => (bytes / (double)Gb, Strings.Size_Gigabytes),
            >= Mb => (bytes / (double)Mb, Strings.Size_Megabytes),
            _ => (bytes / (double)Kb, Strings.Size_Kilobytes),
        };

        double rounded = Math.Round(value, 1, MidpointRounding.AwayFromZero);
        if (rounded >= Kb && template != Strings.Size_Gigabytes)
        {
            (rounded, template) = template == Strings.Size_Kilobytes
                ? (1.0, Strings.Size_Megabytes)
                : (1.0, Strings.Size_Gigabytes);
        }
        return string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse(template), rounded.ToString("0.0", CultureInfo.InvariantCulture));
    }
}
