using System.Globalization;

namespace SavegameBunker.Core.Domain;

/// <summary>Whether an archive holds everything the backup meant to capture.</summary>
public enum ArchiveKind
{
    /// <summary>Nothing was skipped.</summary>
    Complete,

    /// <summary>At least one path could not be read, so the archive is not a complete copy (the <c>-partial</c> marker).</summary>
    Partial,
}

/// <summary>
/// The name of an archive file, parsed and produced in one place (CONT-02):
/// <c>yyyy-MM-dd_HHmmss[-pre-restore][-partial][-N].zip</c>.
/// </summary>
/// <remarks>
/// v1 archives stay in users' backup folders, so <see cref="Parse"/> reads every v1 form (bare,
/// <c>-pre-restore</c>, <c>-partial</c>, <c>-pre-restore-partial</c>, and <c>-N</c> after any of
/// them). v2 produces only the bare, <c>-partial</c> and <c>-N</c> forms and never
/// <c>-pre-restore</c> (OD15: a safety copy is an ordinary backup); an existing
/// <c>-pre-restore</c> name is reported through <see cref="IsLegacySafetyCopy"/> and stays listed
/// (BHV-BACKUP-101).
///
/// The parser is hand-written over ASCII digits: .NET's <c>\d</c> and <c>int.Parse</c> accept
/// Arabic-Indic digits, which would make a hand-renamed file look like an archive (T-02-23).
/// The sequence has no leading zero and at most nine digits, so <c>-0</c> and <c>-01</c> are not
/// archive names. Markers and the extension match without regard to case, as v1's own-name rule
/// did; v1's <c>IsPartial</c> was case-sensitive, so a name that v1 read as complete because of
/// its marker's case is read as partial here. Names are produced and parsed with
/// <see cref="CultureInfo.InvariantCulture"/>, so a Thai or Persian calendar still yields a
/// Gregorian year.
///
/// Two rules differ from v1 on purpose (review 02-07). <see cref="TakenAt"/> of every suffixed name
/// comes from the 17 timestamp characters; v1 read it only from a bare name and fell back to the
/// file's modified time for any suffix (<c>BackupService.cs:517-523@v1.0.2</c>). And sequences
/// order numerically (<see cref="ArchiveNameComparer"/>); v1 sorted the path as a string. So
/// "newest" in a mixed folder can pick a different file than v1 did.
///
/// The backup engine passes <c>TimeProvider.GetLocalNow()</c> to <see cref="ForBackup"/> and owns the
/// collision limit. The name is a label; for a v2 archive the manifest is the truth.
/// </remarks>
public sealed class ArchiveName : IEquatable<ArchiveName>
{
    private const string TimestampFormat = "yyyy-MM-dd_HHmmss";
    private const string Extension = ".zip";
    private const string LegacySafetyMarker = "-pre-restore";
    private const string PartialMarker = "-partial";
    private const int MaxSequence = 999_999_999;

    private ArchiveName(string fileName, DateTime takenAt, ArchiveKind kind, bool isLegacySafetyCopy, int sequence)
    {
        FileName = fileName;
        TakenAt = takenAt;
        Kind = kind;
        IsLegacySafetyCopy = isLegacySafetyCopy;
        Sequence = sequence;
    }

    /// <summary>The file name, including the extension, as it was parsed or produced.</summary>
    public string FileName { get; }

    /// <summary>The wall-clock time written in the name (<see cref="DateTimeKind.Unspecified"/>), to the second.</summary>
    public DateTime TakenAt { get; }

    /// <summary>Complete, or Partial when the name carries <c>-partial</c>.</summary>
    public ArchiveKind Kind { get; }

    /// <summary>True for a v1 <c>-pre-restore</c> archive. v2 never writes the marker (OD15).</summary>
    public bool IsLegacySafetyCopy { get; }

    /// <summary>The collision number (<c>-N</c>), or 0 when the name has none.</summary>
    public int Sequence { get; }

    /// <summary>Reads a file name, or returns null when it is not an archive name of this app.</summary>
    public static ArchiveName? Parse(string? fileName)
    {
        if (fileName is null || !fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string stem = fileName[..^Extension.Length];
        if (stem.Length < TimestampFormat.Length || !HasTimestampShape(stem))
        {
            return null;
        }

        if (!DateTime.TryParseExact(
                stem[..TimestampFormat.Length],
                TimestampFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime takenAt))
        {
            return null;
        }

        int position = TimestampFormat.Length;
        bool legacy = Consume(stem, ref position, LegacySafetyMarker);
        bool partial = Consume(stem, ref position, PartialMarker);

        int sequence = 0;
        if (position < stem.Length)
        {
            sequence = ParseSequence(stem, position);
            if (sequence == 0)
            {
                return null;
            }
        }

        return new ArchiveName(fileName, takenAt, partial ? ArchiveKind.Partial : ArchiveKind.Complete, legacy, sequence);
    }

    /// <summary>
    /// The name for a backup taken at <paramref name="localNow"/> (the wall-clock part is used),
    /// truncated to the second. Only the forms v2 writes: bare or <c>-partial</c>.
    /// </summary>
    public static ArchiveName ForBackup(DateTimeOffset localNow, ArchiveKind kind)
    {
        DateTime wallClock = localNow.DateTime;
        var takenAt = new DateTime(wallClock.Ticks - (wallClock.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Unspecified);
        return Build(takenAt, kind, isLegacySafetyCopy: false, sequence: 0);
    }

    /// <summary>The same archive under the collision name <c>-<paramref name="sequence"/></c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="sequence"/> is below 1 or above nine digits.</exception>
    public ArchiveName WithSequence(int sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sequence, MaxSequence);
        return Build(TakenAt, Kind, IsLegacySafetyCopy, sequence);
    }

    /// <summary>Equal when the file names are equal, ignoring case.</summary>
    public bool Equals(ArchiveName? other) =>
        other is not null && string.Equals(FileName, other.FileName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as ArchiveName);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(FileName);

    /// <inheritdoc />
    public override string ToString() => FileName;

    private static ArchiveName Build(DateTime takenAt, ArchiveKind kind, bool isLegacySafetyCopy, int sequence)
    {
        string name = string.Concat(
            takenAt.ToString(TimestampFormat, CultureInfo.InvariantCulture),
            isLegacySafetyCopy ? LegacySafetyMarker : string.Empty,
            kind == ArchiveKind.Partial ? PartialMarker : string.Empty,
            sequence > 0 ? "-" + sequence.ToString(CultureInfo.InvariantCulture) : string.Empty,
            Extension);
        return new ArchiveName(name, takenAt, kind, isLegacySafetyCopy, sequence);
    }

    // The shape only; whether the numbers form a real date is TryParseExact's job.
    private static bool HasTimestampShape(string stem)
    {
        for (int i = 0; i < TimestampFormat.Length; i++)
        {
            bool ok = i switch
            {
                4 or 7 => stem[i] == '-',
                10 => stem[i] == '_',
                _ => IsAsciiDigit(stem[i]),
            };
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    private static bool Consume(string stem, ref int position, string marker)
    {
        if (!stem.AsSpan(position).StartsWith(marker, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        position += marker.Length;
        return true;
    }

    // "-" then one to nine ASCII digits, the first not zero. Returns 0 for anything else.
    private static int ParseSequence(string stem, int position)
    {
        int digits = stem.Length - position - 1;
        if (stem[position] != '-' || digits is < 1 or > 9 || stem[position + 1] is < '1' or > '9')
        {
            return 0;
        }

        int value = 0;
        for (int i = position + 1; i < stem.Length; i++)
        {
            if (!IsAsciiDigit(stem[i]))
            {
                return 0;
            }

            value = (value * 10) + (stem[i] - '0');
        }

        return value;
    }

    private static bool IsAsciiDigit(char c) => c is >= '0' and <= '9';
}
