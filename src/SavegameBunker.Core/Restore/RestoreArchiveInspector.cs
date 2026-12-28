using System.IO.Compression;
using System.Text;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>What <see cref="RestoreArchiveInspector"/> decided about an archive.</summary>
internal enum InspectionVerdict
{
    /// <summary>The archive can be extracted as it stands; <see cref="ArchiveInspection.Plan"/> says how.</summary>
    Usable,

    /// <summary>The archive is definitively not restorable (missing, damaged, hostile, over a limit, another game's); the question is not asked.</summary>
    Refused,

    /// <summary>The archive could not be read now (access denied, a sharing lock, an offline cloud file); the question is still asked and the inspection runs again before the journal.</summary>
    Inconclusive,
}

/// <summary>The result of one inspection.</summary>
/// <param name="Verdict">Whether the archive is usable, refused, or could not be judged now.</param>
/// <param name="Manifest">
/// The manifest of a v2 archive; <c>null</c> for a legacy archive, for a stale manifest beside changed saves and for any verdict
/// but <see cref="InspectionVerdict.Usable"/>. A stale manifest that only lost its empty folders is kept as a copy without them,
/// so its files are still checked against their SHA-256.
/// </param>
/// <param name="Plan">What to extract; <c>null</c> unless <see cref="InspectionVerdict.Usable"/>.</param>
/// <param name="Error">Why the archive was refused or could not be judged; <c>null</c> when usable.</param>
/// <param name="HasStaleManifest">
/// The archive is a v1 backup that carries the list of files of an older v2 archive (D-04). Such a list is never trusted:
/// the user is told before the question, and the archive never counts as verified against it.
/// </param>
internal sealed record ArchiveInspection(InspectionVerdict Verdict, Manifest? Manifest, ExtractionPlan? Plan, OperationError? Error, bool HasStaleManifest = false)
{
    internal static ArchiveInspection Refused(OperationError error) => new(InspectionVerdict.Refused, null, null, error);

    internal static ArchiveInspection Inconclusive(OperationError error) => new(InspectionVerdict.Inconclusive, null, null, error);

    internal static ArchiveInspection Usable(Manifest? manifest, ExtractionPlan plan) => new(InspectionVerdict.Usable, manifest, plan, null);

    // With no manifest the engine and the recovery check the extracted files by CRC-32 and length, as for a legacy archive.
    internal static ArchiveInspection Stale(ExtractionPlan plan) => new(InspectionVerdict.Usable, null, plan, null, HasStaleManifest: true);
}

/// <summary>
/// The structural check of an archive before the restore asks the user anything (RST-03, research D11). The archive is
/// untrusted input: a v1 archive, a hand-renamed file or a crafted ZIP all reach the same engine, so everything that
/// cannot be extracted as it stands is refused here, with nothing written.
/// </summary>
/// <remarks>
/// It reads the central directory and the manifest entry and never decompresses a payload entry. A refusal is definitive
/// (not found, not a ZIP, truncated, hostile, over a limit, another game's) and stops before the question. A failure to
/// read the file (access denied, a sharing lock, an offline cloud file) is only <see cref="InspectionVerdict.Inconclusive"/>:
/// the question is still asked, as v1 did, and the inspection runs again after the safety copy (research Pitfall 1).
///
/// A manifest that does not match its files means a refusal, with one narrow exception (D-04). v1.0.2 restoring a v2
/// archive leaves <c>.savegamebunker/manifest.json</c> in the save folder and packs it into its next backup, and a player
/// who returns to v2 must not lose the backups made in between. Such an archive is recognised only when the ZIP is built
/// the way v1 builds one and either a save is newer than the list and not newer than the archive's name, or only the empty
/// folders of the list are missing (v1 writes no folder entry). Nothing proves who made an archive; whatever cannot be told
/// to be such a backup is refused.
/// </remarks>
internal sealed class RestoreArchiveInspector(IFileOperations files, TimeProvider clock)
{
    /// <summary>
    /// The most file entries an archive may declare outside <c>.savegamebunker/</c> (the app's own manifest does not count):
    /// SPEC's restore limit, a zip-bomb guard that no known game's saves come near (RST-03, BHV-RESTORE-030).
    /// </summary>
    internal const int MaxEntries = 100_000;

    /// <summary>
    /// The most folder entries an archive may declare. SPEC names no number; the review of plan 05-05 capped folders at the
    /// file limit, because a flood of folder entries costs a restore the same walk as a flood of files.
    /// </summary>
    internal const int MaxFolderEntries = 100_000;

    /// <summary>The most uncompressed bytes the central directory may declare in all: 32 GiB, SPEC's restore limit (BHV-RESTORE-031).</summary>
    internal const long MaxTotalBytes = 32L * 1024 * 1024 * 1024;

    // The app writes one manifest into its own folder; a handful of entries there is already odd, thousands are a flood.
    private const int MaxReservedEntries = 16;

    // Explicit, because an entry without the UTF-8 flag is otherwise read in the machine's code page (RESEARCH F10).
    private static readonly UTF8Encoding EntryNames = new(encoderShouldEmitUTF8Identifier: false);

    private readonly IFileOperations _files = files;
    private readonly TimeProvider _clock = clock;

    /// <summary>
    /// Inspects the archive at <paramref name="archivePath"/> for <paramref name="game"/>. Never throws for a file
    /// problem; only a cancellation throws.
    /// </summary>
    /// <param name="archivePath">The archive, opened through the bounded retry on a sharing violation.</param>
    /// <param name="game">The game being restored; a v2 archive of another game is refused (RST-03).</param>
    /// <param name="ct">Cancels the inspection.</param>
    public async Task<ArchiveInspection> InspectAsync(string archivePath, GameId game, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(archivePath);
        ArgumentNullException.ThrowIfNull(game);
        try
        {
            Result<Stream> opened = await ArchiveOpener.OpenAsync(_files, _clock, archivePath, ct).ConfigureAwait(false);
            if (!opened.IsSuccess)
            {
                return FromReadError(opened.Error!);
            }

            Stream stream = opened.Value!;
            await using (stream.ConfigureAwait(false))
            {
                ZipArchive zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: false, EntryNames, ct).ConfigureAwait(false);
                await using (zip.ConfigureAwait(false))
                {
                    return await InspectEntriesAsync(zip, archivePath, game, ct).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex))
        {
            // First: EndOfStreamException is an IOException, and a damaged archive is not a read failure.
            return ArchiveInspection.Refused(Corrupt(archivePath, ex.Message));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return FromReadError(ArchiveOpener.ToError(archivePath, ex));
        }
    }

    /// <summary>
    /// Whether <paramref name="entryName"/> lies in the app's own <c>.savegamebunker</c> folder, with the trailing dots
    /// and spaces Windows strips from a name, the way <see cref="ArchiveStore"/> reads the reserved folder.
    /// </summary>
    internal static bool IsInReservedArea(string entryName)
    {
        int cut = entryName.IndexOfAny(['/', '\\']);
        string first = (cut < 0 ? entryName : entryName[..cut]).TrimEnd('.', ' ');
        return string.Equals(first, ".savegamebunker", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<ArchiveInspection> InspectEntriesAsync(ZipArchive zip, string path, GameId game, CancellationToken ct)
    {
        // The declared limits come first and read no name, so a flood of entries is refused before it costs a validation each.
        ArchiveInspection? tooLarge = CheckLimits(zip, path);
        if (tooLarge is not null)
        {
            return tooLarge;
        }

        ArchiveInspection? badName = ReadEntries(zip, path, out ArchiveEntries entries);
        if (badName is not null)
        {
            return badName;
        }

        (List<(ZipArchiveEntry Entry, string Key)> fileEntries, List<string> directoryKeys, List<(ZipArchiveEntry Entry, ArchiveEntryPath Name)> legacyFiles, List<ArchiveEntryPath> folderNames) = entries;

        ArchiveInspection? clash = CheckFileFolderClash(fileEntries, path);
        if (clash is not null)
        {
            return clash;
        }

        if (legacyFiles.Count == 0 && folderNames.Count == 0)
        {
            return ArchiveInspection.Refused(OperationError.Of(ErrorCode.ArchiveEmpty, path));
        }

        Result<Manifest?> read = await ArchiveStore.ReadManifestEntryAsync(zip, path, ct).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return ArchiveInspection.Refused(read.Error!);
        }

        if (read.Value is not { } manifest)
        {
            return ArchiveInspection.Usable(null, LegacyPlan(legacyFiles, folderNames));
        }

        if (!string.Equals(manifest.GameId, game.Value, StringComparison.Ordinal))
        {
            return ArchiveInspection.Refused(OperationError.Of(ErrorCode.ArchiveGameMismatch, path));
        }

        if (manifest.Files.Select(file => file.Path).Concat(manifest.EmptyDirectories).Any(IsInReservedArea))
        {
            // The extractor refuses the reserved area with an exception; the question is not asked for such a manifest.
            return ArchiveInspection.Refused(
                OperationError.Of(ErrorCode.ArchiveManifestInvalid, path).WithDetail("An entry lies in the reserved area."));
        }

        Dictionary<string, ManifestFile> expected = manifest.Files.ToDictionary(file => file.Path, WindowsPathComparer.Instance);
        List<(ZipArchiveEntry Entry, string Key)> payload = PayloadOf(fileEntries);

        // Asked before the membership check: a save overwritten with the same length passes it, and its restore would then
        // end as a failed verification.
        ArchiveInspection? v1Backup = RecogniseV1Backup(manifest, path, entries, expected, payload);
        if (v1Backup is not null)
        {
            return v1Backup;
        }

        Result<VerifiedArchive>? membership = ArchiveVerifier.CheckMembership(path, manifest, expected, payload, directoryKeys);
        if (membership is not null)
        {
            return ArchiveInspection.Refused(membership.Error!);
        }

        return PlanOf(manifest, path);
    }

    /// <summary>
    /// Why the list of files inside the open ZIP cannot be taken as the description of that ZIP, or null when it fits: the
    /// files agree in name, spelling, count and length, the folder entries are the listed empty folders, and the archive is
    /// not recognised as a v1 backup with a stale list (D-04). The status read asks this before it compares saves with a list
    /// (<see cref="ArchiveStore"/>). Only the central directory is looked at, never an entry's bytes, so a changed file of
    /// the same length whose time is older than the list cannot be told apart.
    /// </summary>
    /// <param name="zip">The open archive.</param>
    /// <param name="manifest">The list read from it.</param>
    /// <param name="path">The archive's path; its file name is part of the recognition.</param>
    internal static OperationError? ListMismatch(ZipArchive zip, Manifest manifest, string path)
    {
        ArchiveInspection? badName = ReadEntries(zip, path, out ArchiveEntries entries);
        if (badName is not null)
        {
            return badName.Error;
        }

        Dictionary<string, ManifestFile> expected = manifest.Files.ToDictionary(file => file.Path, WindowsPathComparer.Instance);
        List<(ZipArchiveEntry Entry, string Key)> payload = PayloadOf(entries.Files);
        if (RecogniseV1Backup(manifest, path, entries, expected, payload) is not null)
        {
            return Corrupt(path, "The list of files is the one of an older backup.");
        }

        Result<VerifiedArchive>? membership = ArchiveVerifier.CheckMembership(path, manifest, expected, payload, entries.DirectoryKeys);
        if (membership is not null)
        {
            return membership.Error;
        }

        return payload.All(file => expected[file.Key].Length == file.Entry.Length)
            ? null
            : Corrupt(path, "A file has another length than the list of files says.");
    }

    // What the central directory holds, every name validated: the inspection and the status read both start from this.
    private sealed record ArchiveEntries(
        List<(ZipArchiveEntry Entry, string Key)> Files,
        List<string> DirectoryKeys,
        List<(ZipArchiveEntry Entry, ArchiveEntryPath Name)> Saves,
        List<ArchiveEntryPath> Folders);

    // Null when every entry name is one the app can extract; otherwise the refusal.
    private static ArchiveInspection? ReadEntries(ZipArchive zip, string path, out ArchiveEntries entries)
    {
        List<(ZipArchiveEntry Entry, string Key)> fileEntries = [];
        List<ArchiveEntryPath> folderNames = [];
        List<(ZipArchiveEntry Entry, ArchiveEntryPath Name)> legacyFiles = [];
        List<string> directoryKeys = [];
        entries = new ArchiveEntries(fileEntries, directoryKeys, legacyFiles, folderNames);
        Dictionary<string, string> spellings = new(WindowsPathComparer.Instance);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            string raw = entry.FullName;
            if (raw.Contains('\\', StringComparison.Ordinal))
            {
                // A ZIP name is written with '/' (APPNOTE 4.4.17); another tool's backslash would be a literal character to a reader that follows the spec.
                return ArchiveInspection.Refused(
                    OperationError.Of(ErrorCode.VerificationFailed, path).WithDetail($"{raw.Replace('\\', '/')}: the entry name contains a backslash."));
            }

            Result<ArchiveEntryPath> name = ArchiveEntryPath.Validate(raw);
            if (!name.IsSuccess)
            {
                return ArchiveInspection.Refused(name.Error!);
            }

            string key = string.Join('/', name.Value!.Segments);
            if (!spellings.TryAdd(key, raw))
            {
                return ArchiveInspection.Refused(
                    Corrupt(path, $"Two entries share a name under the Windows name comparison: '{spellings[key]}' and '{raw}'."));
            }

            if (name.Value.IsDirectory)
            {
                directoryKeys.Add(key);
                if (!IsInReservedArea(raw))
                {
                    folderNames.Add(name.Value);
                }
            }
            else
            {
                fileEntries.Add((entry, key));
                if (!IsInReservedArea(raw))
                {
                    legacyFiles.Add((entry, name.Value));
                }
            }
        }

        return null;
    }

    // Every file but the list itself.
    private static List<(ZipArchiveEntry Entry, string Key)> PayloadOf(List<(ZipArchiveEntry Entry, string Key)> fileEntries) =>
        [.. fileEntries.Where(file => !WindowsPathComparer.Instance.Equals(file.Key, ArchivePayload.ManifestEntryName))];

    // The two shapes of a v1 backup with a stale list (D-04), or null for an archive that is neither.
    private static ArchiveInspection? RecogniseV1Backup(
        Manifest manifest,
        string path,
        ArchiveEntries entries,
        Dictionary<string, ManifestFile> expected,
        List<(ZipArchiveEntry Entry, string Key)> payload)
    {
        if (!IsBuiltAsV1Builds(entries.Files, entries.DirectoryKeys))
        {
            return null;
        }

        ZipArchiveEntry list = entries.Files.Single(file => WindowsPathComparer.Instance.Equals(file.Key, ArchivePayload.ManifestEntryName)).Entry;
        DateTime listWritten = PhysicalFileOperations.EntryWallClock(list);
        if (HasSaveChangedSince(manifest, listWritten, expected, entries.Saves, path))
        {
            return ArchiveInspection.Stale(LegacyPlan(entries.Saves, entries.Folders));
        }

        return LostOnlyItsEmptyFolders(manifest, listWritten, expected, entries.Saves, payload, path)
            ? WithoutEmptyFolders(manifest, path)
            : null;
    }

    private static ExtractionPlan LegacyPlan(List<(ZipArchiveEntry Entry, ArchiveEntryPath Name)> legacyFiles, List<ArchiveEntryPath> folderNames) =>
        new([.. legacyFiles.Select(file => new ExtractionEntry(file.Name, null, file.Entry.Length))], folderNames);

    // What every v1 backup looks like, whatever its manifest says (D-04).
    private static bool IsBuiltAsV1Builds(List<(ZipArchiveEntry Entry, string Key)> fileEntries, List<string> directoryKeys) =>
        // v1 never writes a folder entry.
        directoryKeys.Count == 0
        // v1 walks a folder's files first and then its subfolders, on every file system.
        && IsInWalkOrder(fileEntries.Select(file => file.Key));

    // No file follows once its folder has been left, or once a subfolder of its folder has been entered. The order inside
    // one folder's listing depends on the file system and is not looked at.
    private static bool IsInWalkOrder(IEnumerable<string> keys)
    {
        HashSet<string> left = new(WindowsPathComparer.Instance);
        string[] open = [];
        foreach (string key in keys)
        {
            string[] folder = key.Split('/')[..^1];
            int shared = 0;
            while (shared < open.Length && shared < folder.Length && WindowsPathComparer.Instance.Equals(open[shared], folder[shared]))
            {
                shared++;
            }

            if (shared == folder.Length && shared < open.Length)
            {
                return false;
            }

            for (int depth = shared + 1; depth <= open.Length; depth++)
            {
                left.Add(string.Join('/', open[..depth]));
            }

            for (int depth = shared + 1; depth <= folder.Length; depth++)
            {
                if (left.Contains(string.Join('/', folder[..depth])))
                {
                    return false;
                }
            }

            open = folder;
        }

        return true;
    }

    // A save played after the downgrade is newer than the list and older than the name v1 gave the backup that holds it. A
    // save that a tool put into a finished v2 archive is newer than that archive's name. All times are wall-clock digits:
    // v1 and v2 both write local ones, so no time zone is computed.
    private static bool HasSaveChangedSince(
        Manifest manifest,
        DateTime listWritten,
        Dictionary<string, ManifestFile> expected,
        List<(ZipArchiveEntry Entry, ArchiveEntryPath Name)> saves,
        string path)
    {
        if (ArchiveName.Parse(Path.GetFileName(path)) is not { } name)
        {
            return false;
        }

        return saves.Any(save =>
            PhysicalFileOperations.EntryWallClock(save.Entry) <= name.TakenAt && IsNewerThanTheList(manifest, listWritten, expected, save));
    }

    // Newer than the entry of the list, and not only because the file had a time after the list's creation already when the
    // list was made: that would be no sign of play.
    private static bool IsNewerThanTheList(
        Manifest manifest,
        DateTime listWritten,
        Dictionary<string, ManifestFile> expected,
        (ZipArchiveEntry Entry, ArchiveEntryPath Name) save) =>
        PhysicalFileOperations.EntryWallClock(save.Entry) > listWritten
        && (!expected.TryGetValue(string.Join('/', save.Name.Segments), out ManifestFile? listed) || listed.LastWriteUtc <= manifest.CreatedUtc);

    // v1 writes no folder entry, so an unchanged v1 backup misses exactly the empty folders its stale list names. Everything
    // else must match the list: no newer file, and every file by name, spelling, count and length.
    private static bool LostOnlyItsEmptyFolders(
        Manifest manifest,
        DateTime listWritten,
        Dictionary<string, ManifestFile> expected,
        List<(ZipArchiveEntry Entry, ArchiveEntryPath Name)> saves,
        List<(ZipArchiveEntry Entry, string Key)> payload,
        string path) =>
        manifest.EmptyDirectories.Count > 0
        && !saves.Any(save => IsNewerThanTheList(manifest, listWritten, expected, save))
        // The list's own folders as the archive's folder keys: the one difference this shape allows.
        && ArchiveVerifier.CheckMembership(path, manifest, expected, payload, [.. manifest.EmptyDirectories]) is null
        && payload.All(file => expected[file.Key].Length == file.Entry.Length);

    // The list keeps the SHA-256 of every file, so those are still checked after extraction; only its empty folders are ignored.
    private static ArchiveInspection WithoutEmptyFolders(Manifest manifest, string path)
    {
        Manifest files = Manifest.Create(
            manifest.GameId,
            manifest.SaveDirTemplate,
            manifest.CreatedUtc,
            manifest.Files,
            [],
            manifest.Skipped,
            manifest.ChangedWhileRead);
        ArchiveInspection planned = PlanOf(files, path);
        return planned.Verdict == InspectionVerdict.Usable ? planned with { HasStaleManifest = true } : planned;
    }

    // From the central directory alone: file and folder entries outside the app's own folder are counted separately and
    // counting stops at the first entry past a cap; the declared sizes are summed without ever overflowing.
    private static ArchiveInspection? CheckLimits(ZipArchive zip, string path)
    {
        int files = 0;
        int folders = 0;
        int reserved = 0;
        long total = 0;
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            string name = entry.FullName;
            if (IsInReservedArea(name))
            {
                // Not counted as save files, but not free either: the app writes one manifest, never a flood.
                if (++reserved > MaxReservedEntries)
                {
                    return TooLarge(path, $"more than {MaxReservedEntries} entries in the reserved folder");
                }

                continue;
            }

            if (name.EndsWith('/') || name.EndsWith('\\'))
            {
                if (++folders > MaxFolderEntries)
                {
                    return TooLarge(path, $"more than {MaxFolderEntries:N0} folder entries");
                }

                continue;
            }

            if (++files > MaxEntries)
            {
                return TooLarge(path, $"more than {MaxEntries:N0} file entries");
            }

            long length = entry.Length;
            if (length < 0)
            {
                return ArchiveInspection.Refused(Corrupt(path, "An entry declares a negative length."));
            }

            // length > Max - total is the same test as total + length > Max, without the sum that could wrap.
            if (length > MaxTotalBytes - total)
            {
                return TooLarge(path, "more than 32 GiB declared in all");
            }

            total += length;
        }

        return null;
    }

    // A file entry whose path is also a folder of another file entry cannot be extracted; folder entries take no part, so
    // 'sub/' beside 'sub/file.dat' (the layout 7-Zip writes) stays usable.
    private static ArchiveInspection? CheckFileFolderClash(List<(ZipArchiveEntry Entry, string Key)> fileEntries, string path)
    {
        Dictionary<string, string> folderOf = new(WindowsPathComparer.Instance);
        foreach ((_, string key) in fileEntries)
        {
            for (int cut = key.IndexOf('/', StringComparison.Ordinal); cut >= 0; cut = key.IndexOf('/', cut + 1))
            {
                folderOf.TryAdd(key[..cut], key);
            }
        }

        foreach ((_, string key) in fileEntries)
        {
            if (folderOf.TryGetValue(key, out string? inside))
            {
                return ArchiveInspection.Refused(Corrupt(path, $"The file '{key}' is also a folder: '{inside}' lies below it."));
            }
        }

        return null;
    }

    private static ArchiveInspection TooLarge(string path, string reason) =>
        ArchiveInspection.Refused(OperationError.Of(ErrorCode.ArchiveTooLarge, path).WithDetail($"The archive declares {reason}."));

    // The v2 plan follows the manifest's ordinal order; an entry name the manifest spells in a way the extractor refuses is a bad manifest.
    private static ArchiveInspection PlanOf(Manifest manifest, string path)
    {
        List<ExtractionEntry> entries = [];
        foreach (ManifestFile file in manifest.Files)
        {
            Result<ArchiveEntryPath> name = ArchiveEntryPath.Validate(file.Path);
            if (!name.IsSuccess)
            {
                return ArchiveInspection.Refused(OperationError.Of(ErrorCode.ArchiveManifestInvalid, path).WithDetail(file.Path));
            }

            entries.Add(new ExtractionEntry(name.Value!, file.LastWriteUtc, file.Length));
        }

        List<ArchiveEntryPath> directories = [];
        foreach (string directory in manifest.EmptyDirectories)
        {
            Result<ArchiveEntryPath> name = ArchiveEntryPath.Validate(directory + "/");
            if (!name.IsSuccess)
            {
                return ArchiveInspection.Refused(OperationError.Of(ErrorCode.ArchiveManifestInvalid, path).WithDetail(directory));
            }

            directories.Add(name.Value!);
        }

        return ArchiveInspection.Usable(manifest, new ExtractionPlan(entries, directories));
    }

    // A missing file is final; every other way of failing to read it may pass by the time the lock or the sync client lets go.
    private static ArchiveInspection FromReadError(OperationError error) =>
        error.Code == ErrorCode.ArchiveNotFound ? ArchiveInspection.Refused(error) : ArchiveInspection.Inconclusive(error);

    private static OperationError Corrupt(string path, string reason) =>
        OperationError.Of(ErrorCode.ArchiveCorrupt, path).WithDetail(reason);
}
