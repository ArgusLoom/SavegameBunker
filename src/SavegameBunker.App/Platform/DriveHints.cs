using System.IO;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Platform;

/// <summary>
/// Computes a starting folder for the backup folder picker, and names the kind of drive a chosen folder is on for the status
/// line of the first-backup dialog. The backup destination itself is always whatever the user picks in that dialog; nothing here
/// feeds a backup root or a backup operation, directly or indirectly.
/// </summary>
/// <remarks>
/// SPEC.md's *Backup destination* section permits exactly this one use of volume type, "used only to
/// pick a sensible starting folder in the picker", and forbids every other use: no code path may
/// refuse, redirect or relocate a backup based on where it points. A future reader must not mistake
/// this for an eligibility rule; the folder the user chooses is honoured unchanged regardless of
/// what this class returns. <see cref="Inspect"/> is the one other reader of a drive type: it turns the type into a word
/// for a status line, and the dialog shows that word without ever deciding on it.
/// </remarks>
internal static class DriveHints
{
    /// <summary>
    /// The pure selection rule, given a snapshot of the machine's volumes and its system root.
    /// Takes a tuple sequence rather than <see cref="DriveInfo"/> because <see cref="DriveInfo"/>
    /// cannot be constructed for a non-existent drive in a test.
    /// </summary>
    /// <remarks>
    /// <see cref="DriveType.Network"/> never qualifies: <see cref="DriveInfo.IsReady"/> on a stale
    /// mapped network drive blocks for the SMB timeout, and this call sits directly in front of a
    /// picker the user is waiting on. A share is also not a volume the user can carry away; the
    /// picker still lets the user browse to any share, only the starting folder differs.
    /// </remarks>
    internal static string? ChooseStartFolder(IEnumerable<(string Root, DriveType Type, bool IsReady)> volumes, string systemRoot)
    {
        ArgumentNullException.ThrowIfNull(volumes);

        var qualifying = volumes.Where(v =>
            v.IsReady &&
            (v.Type == DriveType.Removable ||
                (v.Type == DriveType.Fixed && !string.Equals(v.Root, systemRoot, StringComparison.OrdinalIgnoreCase))));

        var ordered = qualifying
            .OrderBy(v => v.Type == DriveType.Removable ? 0 : 1)
            .ThenBy(v => v.Root, StringComparer.OrdinalIgnoreCase);

        return ordered.FirstOrDefault().Root;
    }

    /// <summary>
    /// Whether <see cref="DriveInfo.IsReady"/> may be read for a volume of the given type.
    /// IsReady on a stale mapped network drive blocks for the SMB timeout and is slow on optical
    /// drives, and only Fixed and Removable volumes can ever be chosen by
    /// <see cref="ChooseStartFolder"/>, so the readiness probe is skipped for every other type.
    /// </summary>
    internal static bool ShouldProbeReadiness(DriveType type) =>
        type == DriveType.Fixed || type == DriveType.Removable;

    /// <summary>The word kind of a drive type, for the status line of the first-backup dialog; display only, nothing decides on it.</summary>
    internal static DriveKind KindOf(DriveType type) => type switch
    {
        DriveType.Fixed => DriveKind.Fixed,
        DriveType.Removable => DriveKind.Removable,
        DriveType.Network => DriveKind.Network,
        _ => DriveKind.Unknown,
    };

    /// <summary>The drive <paramref name="folder"/> is on, for display; null when it cannot be told. Never throws.</summary>
    internal static DriveFacts? Inspect(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        string text = folder.Trim().Replace('/', '\\');
        if (text.Length == 0)
        {
            return null;
        }

        try
        {
            // A share is named by its server and share; no connection is made to it, because DriveInfo does not take one and
            // a dead share would block the dialog.
            if (text.StartsWith(@"\\", StringComparison.Ordinal) && !text.StartsWith(@"\\?\", StringComparison.Ordinal))
            {
                string[] parts = text[2..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
                return parts.Length >= 2 ? new DriveFacts(@"\\" + parts[0] + '\\' + parts[1], DriveKind.Network) : null;
            }

            if (!Path.IsPathFullyQualified(text) || Path.GetPathRoot(text) is not { Length: > 0 } root)
            {
                return null;
            }

            return new DriveFacts(root.TrimEnd('\\'), KindOf(new DriveInfo(root).DriveType));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Enumerates the machine's drives and hands them to <see cref="ChooseStartFolder"/>. Never
    /// throws across its boundary, because a failure here must never block the picker.
    /// </summary>
    internal static string? SuggestBackupStartFolder()
    {
        string? systemRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        if (string.IsNullOrWhiteSpace(systemRoot))
            return null;

        DriveInfo[] drives;
        try
        {
            drives = DriveInfo.GetDrives();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var volumes = new List<(string Root, DriveType Type, bool IsReady)>();
        foreach (DriveInfo drive in drives)
        {
            try
            {
                DriveType type = drive.DriveType;
                volumes.Add((drive.RootDirectory.FullName, type, ShouldProbeReadiness(type) && drive.IsReady));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }
        }

        return ChooseStartFolder(volumes, systemRoot);
    }
}
