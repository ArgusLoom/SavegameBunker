using System.Text;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Domain;

/// <summary>
/// A game's id: the name of its folder under the backup root (CONT-01). The type is the one place
/// that rule lives, so a hand-edited catalog id and an id derived from a display name are held to
/// the same test and <c>Path.Combine(backupRoot, id.Value)</c> always names a direct child of the
/// root.
/// </summary>
/// <remarks>
/// Replaces v1's <c>IdSlug</c> (ARCH-07). The id is a non-empty string of ASCII <c>a-z</c>,
/// <c>0-9</c> and <c>-</c> that is not a Windows reserved device name. Validity is decided per
/// UTF-16 code unit against those ASCII ranges, never with a character-class API, so look-alikes
/// (fullwidth letters, the Kelvin sign, Arabic-Indic digits) and surrogate pairs are rejected.
/// The reserved-name rule is the one entry names use too (CONT-03,
/// <see cref="ArchiveEntryPath"/>); it also rejects <c>com0</c> and <c>lpt0</c>, which v1 did not.
/// </remarks>
public sealed record GameId
{
    // Windows creates no folder whose name is longer than 255 characters, and the archives need room in the path too.
    private const int MaxDerivedLength = 100;

    private GameId(string value) => Value = value;

    /// <summary>The id, safe to use as one folder name.</summary>
    public string Value { get; }

    /// <summary>Creates an id, or returns null when <paramref name="value"/> is not a valid one.</summary>
    public static GameId? Create(string? value) => IsValid(value) ? new GameId(value!) : null;

    /// <summary>
    /// True when <paramref name="value"/> is non-empty, every UTF-16 code unit is an ASCII lowercase
    /// letter, a digit or a hyphen, and it is not a reserved device name. An empty id names no
    /// folder at all, so it is never valid.
    /// </summary>
    public static bool IsValid(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        foreach (char c in value)
        {
            bool ok = c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-';
            if (!ok)
            {
                return false;
            }
        }

        return !ArchiveEntryPath.IsReservedDeviceName(value);
    }

    /// <summary>
    /// Derives a candidate id from a display name: lowercase, every code unit outside ASCII
    /// <c>a-z</c>/<c>0-9</c> becomes a hyphen, runs of hyphens collapse to one, and leading and
    /// trailing hyphens are trimmed. Non-ASCII letters are not transliterated. An input with no
    /// <c>a-z</c> or <c>0-9</c> character returns the empty string; the result can still be a
    /// reserved name (<c>con</c>), which <see cref="IsValid"/> rejects. The id is cut after 100
    /// characters, so a very long name still names a folder that can be created.
    /// </summary>
    public static string Derive(string displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        string lowered = displayName.ToLowerInvariant();
        var result = new StringBuilder(lowered.Length);
        bool lastWasHyphen = false;
        foreach (char c in lowered)
        {
            char mapped = c is >= 'a' and <= 'z' or >= '0' and <= '9' ? c : '-';
            if (mapped == '-')
            {
                if (lastWasHyphen)
                {
                    continue;
                }

                lastWasHyphen = true;
            }
            else
            {
                lastWasHyphen = false;
            }

            result.Append(mapped);
        }

        string id = result.ToString().Trim('-');
        return id.Length <= MaxDerivedLength ? id : id[..MaxDerivedLength].TrimEnd('-');
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
