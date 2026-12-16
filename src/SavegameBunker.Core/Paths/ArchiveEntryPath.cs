using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Paths;

/// <summary>
/// A validated archive entry name: the one name rule used by backup (phase 4, entries written) and
/// restore (phase 5, manifest validation before the swap), CONT-03. An archive is a file anyone
/// could have crafted or renamed, so a name that could land outside the restore folder, or that
/// Windows would read as something else, is refused with a typed code (T-02-22).
/// </summary>
/// <remarks>
/// The rules are Windows rules and are written out here, never taken from the host: the
/// <c>Path.GetInvalidFileNameChars</c>, <c>Path.IsPathRooted</c> and <c>Path.IsPathFullyQualified</c>
/// family answers for the host OS and would accept <c>C:x</c> on Linux. Both <c>/</c> and
/// <c>\</c> separate segments. One trailing separator marks a directory entry and is removed before
/// the empty-segment rule runs, so <c>dir/</c> is valid and <c>dir//</c> is not.
///
/// The first failing rule wins, in this order: empty name, rooted name, then per segment from the
/// left: empty segment, <c>.</c> or <c>..</c>, invalid character, reserved device name, trailing
/// dot or space. A name that starts with a letter and a colon (<c>C:x</c>, <c>a:b</c>) is a
/// drive-relative name and reports Rooted; a colon anywhere else is an invalid character, which
/// also blocks NTFS alternate data streams (<c>file:stream</c>).
///
/// Uniqueness of destination names (case collisions; NTFS keeps normalization forms apart) is decided with
/// <see cref="WindowsPathComparer"/>, not here. No segment length limit is applied; NTFS reports an
/// over-long name during staging extraction, before any swap.
/// </remarks>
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

    private ArchiveEntryPath(string value, IReadOnlyList<string> segments, bool isDirectory)
    {
        Value = value;
        Segments = segments;
        IsDirectory = isDirectory;
    }

    /// <summary>The name as given.</summary>
    public string Value { get; }

    /// <summary>The name split on <c>/</c> and <c>\</c>, without the trailing separator of a directory.</summary>
    public IReadOnlyList<string> Segments { get; }

    /// <summary>True when the name ends in a separator, the way a directory entry is written.</summary>
    public bool IsDirectory { get; }

    /// <summary>
    /// The one spelling the entry has inside a ZIP and in the manifest: the segments joined with <c>/</c>
    /// (APPNOTE 4.4.17), plus a trailing <c>/</c> when <see cref="IsDirectory"/>. <see cref="Value"/> keeps the
    /// caller's spelling, which may use <c>\</c>; that must never reach an archive as a literal character.
    /// </summary>
    public string ZipName => string.Join('/', Segments) + (IsDirectory ? "/" : "");

    /// <summary>Checks <paramref name="entryName"/> against the rules above.</summary>
    public static Result<ArchiveEntryPath> Validate(string? entryName)
    {
        if (string.IsNullOrEmpty(entryName))
        {
            return Fail(ErrorCode.ArchiveEntryEmpty);
        }

        if (IsRooted(entryName))
        {
            return Fail(ErrorCode.ArchiveEntryRooted, entryName);
        }

        bool isDirectory = IsSeparator(entryName[^1]);
        string body = isDirectory ? entryName[..^1] : entryName;
        string[] segments = body.Split('/', '\\');

        foreach (string segment in segments)
        {
            if (segment.Length == 0)
            {
                return Fail(ErrorCode.ArchiveEntryEmptySegment, entryName);
            }

            if (segment is "." or "..")
            {
                return Fail(ErrorCode.ArchiveEntryTraversal, entryName);
            }

            if (HasInvalidCharacter(segment))
            {
                return Fail(ErrorCode.ArchiveEntryInvalidCharacter, entryName);
            }

            if (IsReservedDeviceName(segment))
            {
                return Fail(ErrorCode.ArchiveEntryReservedName, entryName, segment);
            }

            if (segment[^1] is '.' or ' ')
            {
                return Fail(ErrorCode.ArchiveEntryTrailingDotOrSpace, entryName, segment);
            }
        }

        return Result.Ok(new ArchiveEntryPath(entryName, segments, isDirectory));
    }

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

    private static Result<ArchiveEntryPath> Fail(ErrorCode code, params string[] arguments) =>
        Result.Fail<ArchiveEntryPath>(OperationError.Of(code, arguments));

    private static bool IsSeparator(char c) => c is '/' or '\\';

    // A leading separator (also the start of a UNC share) or a drive prefix, letter plus colon.
    private static bool IsRooted(string name) =>
        IsSeparator(name[0])
        || (name.Length >= 2 && name[1] == ':' && name[0] is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z'));

    private static bool HasInvalidCharacter(string segment)
    {
        for (int i = 0; i < segment.Length; i++)
        {
            char c = segment[i];
            if (c < ' ' || c is '<' or '>' or ':' or '"' or '|' or '?' or '*')
            {
                return true;
            }

            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < segment.Length && char.IsLowSurrogate(segment[i + 1]))
                {
                    i++;
                    continue;
                }

                return true;
            }

            if (char.IsLowSurrogate(c))
            {
                return true;
            }
        }

        return false;
    }
}
