namespace SavegameBunker.Core.Paths;

/// <summary>
/// The one name rule shared by backup (entry names written, phase 4) and restore (manifest
/// validation before the swap, phase 5), CONT-03. Uniqueness of destination names is decided with
/// <see cref="WindowsPathComparer"/>, not here.
/// </summary>
public sealed class ArchiveEntryPath
{
    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        "COM\u00B9", "COM\u00B2", "COM\u00B3", "LPT\u00B9", "LPT\u00B2", "LPT\u00B3",
        "CONIN$", "CONOUT$",
    };

    /// <summary>
    /// True when Windows treats <paramref name="segment"/> as a device, not a file: the part before
    /// the first dot, with trailing spaces removed, is a reserved name, so <c>nul</c>,
    /// <c>NUL.txt</c> and <c>nul .txt</c> are all devices. The set is CON, PRN, AUX, NUL, COM and
    /// LPT with the digits 0-9 and the superscript digits, CONIN$ and CONOUT$. It also rejects
    /// <c>com0</c> and <c>lpt0</c>, which v1 did not.
    /// </summary>
    /// <remarks>
    /// Shared with <see cref="Domain.GameId"/>, whose id names a folder, so a folder and a file in a
    /// backup cannot be spelled in a way Windows reads as a device (CONT-01, CONT-03).
    /// </remarks>
    internal static bool IsReservedDeviceName(string segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        int dot = segment.IndexOf('.', StringComparison.Ordinal);
        string stem = (dot < 0 ? segment : segment[..dot]).TrimEnd(' ');
        return ReservedDeviceNames.Contains(stem);
    }
}
